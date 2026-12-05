using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private DevelopLayers _finalDevelopment = new();
    private ImageRegion? _finalDevelopRegion;
    public DevelopLayers ActiveDevelopment => SelectedFrame is { IsFinalImage: false } frame ? frame.Model.Development : SelectedStackVersion?.Development ?? _finalDevelopment;
    public DevelopSettings Develop => ActiveDevelopment.Get(DevelopTarget);
    public DevelopTarget DevelopTarget { get; private set; }
    private DevelopTarget _photoDevelopTarget;
    private DevelopTarget PhotoDevelopTargetForNavigation()
    {
        if (EditingDevelopMask is not null) { return DevelopTarget.Full; }
        return SelectedFrame is { IsFinalImage: false } frame && Frames.Contains(frame) ? DevelopTarget : _photoDevelopTarget;
    }
    public List<FrameItemViewModel> SelectedPhotos { get; } = [];
    public bool CanSynchronizeDevelop => !IsBusy && EditingDevelopMask is null && SelectedFrame is { IsFinalImage: false } active && Frames.Any(f => f.IsIncluded && f != active);
    private bool _synchronizeDevelopAutomatically;
    public bool SynchronizeDevelopAutomatically
    {
        get => _synchronizeDevelopAutomatically;
        set
        {
            if (!CanEditPhotoSettings || !SetProperty(ref _synchronizeDevelopAutomatically, value)) { return; }
            if (value) { SynchronizeDevelop(); }
        }
    }
    private void ResetPhotoSynchronization()
    {
        _photoDevelopTarget = DevelopTarget.Full;
        _synchronizeDevelopAutomatically = false;
        _synchronizePollutionAutomatically = false;
        OnPropertyChanged(nameof(SynchronizeDevelopAutomatically));
        OnPropertyChanged(nameof(SynchronizePollutionAutomatically));
    }
    public bool CanEditPhotoSettings => !IsBusy && EditingDevelopMask is null && SelectedFrame is { IsFinalImage: false };
    public void NotifyDevelopSelection()
    {
        OnPropertyChanged(nameof(CanSynchronizeDevelop));
        OnPropertyChanged(nameof(CanEditPhotoSettings));
        NotifyPresetActions();
        OnPropertyChanged(nameof(ActiveLightPollution));
    }

    public void SelectDevelopTarget(DevelopTarget target)
    {
        if (IsBusy) { return; }
        RecordUndoCheckpoint();
        CancelDevelopSelection();
        DevelopTarget = target;
        if (_undoState is not null) { _undoState = _undoState with { Active = SelectedFrame, Target = target }; }
        OnPropertyChanged(nameof(DevelopTarget));
        OnPropertyChanged(nameof(CanAdjustDevelop));
        OnPropertyChanged(nameof(Develop));
        if (target != DevelopTarget.Full) { _ = BeginDevelopSelectionAsync(); }
    }
    private void InvalidatePhotoDevelopment()
    {
        _pollutionStackPreview = null;
        _linearFinal = null;
        _linearBefore = null;
        _linearSignature = null;
    }

    public void SynchronizeDevelop(bool recordUndo = true)
    {
        if (recordUndo) { RecordUndoCheckpoint(); }
        CopyDevelopToChecked();
        if (recordUndo) { RecordUndoCheckpoint(); }
    }

    private void CopyDevelopToChecked()
    {
        if (IsBusy || !CanSynchronizeDevelop || SelectedFrame is not { IsFinalImage: false } active) { return; }
        if (DevelopTarget != DevelopTarget.Full && !PhotoDevelopMask(active).IsDefined) { return; }
        string snapshot = JsonSerializer.Serialize(Develop);
        int count = 0;
        foreach (var frame in Frames.Where(f => !f.IsFinalImage && f.IsIncluded && f != active))
        {
            CopyDevelopToFrame(active, frame, snapshot);
            count++;
        }
        InvalidatePhotoDevelopment();
        StatusText = StudioLanguage == "es" ? $"Ajustes de {DevelopRegionName} copiados a {count} fotos marcadas. Las otras zonas se conservan. Vuelve a apilar para actualizar el resultado." : $"{DevelopRegionName} settings copied to {count} checked photos. Other regions are preserved. Stack again to update the result.";
    }

    private void CopyDevelopToFrame(FrameItemViewModel active, FrameItemViewModel frame, string snapshot)
    {
        if (DevelopTarget != DevelopTarget.Full && !PhotoDevelopMask(frame).IsDefined)
        {
            frame.Model.DevelopMask = CopyDevelopMask(PhotoDevelopMask(active));
        }
        frame.Model.Development.Set(DevelopTarget, DevelopForDestination(snapshot, frame.FilePath));
    }
    internal static DevelopSettings DevelopForDestination(string snapshot, string path)
    {
        var copy = JsonSerializer.Deserialize<DevelopSettings>(snapshot)!;
        var capture = PhotoExif.ReadWhiteBalance(path);
        copy.CaptureTemperature = capture?.Kelvin;
        copy.TemperatureOrigin = capture?.Origin ?? TemperatureOrigin.Relative;
        if (copy.KelvinTemperature is not null) { copy.ReferenceTemperature = capture?.Kelvin ?? ColorTemperature.Reference; }
        return copy;
    }
    private int _developRequest;
    private readonly SemaphoreSlim _developSourceGate = new(1);
    private readonly SemaphoreSlim _developRenderGate = new(1);
    private LinearImage? _developPreviewSource;
    private string? _developPreviewKey;

    private bool HasPhotoPollution => Frames.Any(f => f.IsIncluded && f.Model.LightPollution?.Enabled == true);
    private bool NeedsAdvancedProcessing => SkyMethod != GroundStackingMethod.Lighten || GroundMethod != GroundStackingMethod.Lighten || HasPhotoPollution || Advanced.Improved || Advanced.Gaps != GapMethod.Off || Advanced.LightPollution.Enabled || Advanced.SkyNoise.Enabled;

    public void DevelopChanged()
    {
        QueueUndoCheckpoint();
        if (SynchronizeDevelopAutomatically) { SynchronizeDevelop(false); }
        NotifySettingsIndicators();
        if (SelectedFrame is { IsFinalImage: false }) { InvalidatePhotoDevelopment(); }
        ++_previewRequest;
        _nativePreviewCache = null;
        _ = RefreshDevelopPreviewAsync();
    }

    private BitmapSource? RenderDevelopedPhotoPreview(FrameItemViewModel selected, int? maximum, bool corrected, bool overlay, IReadOnlyList<TrailCandidate> trails)
    {
        if ((selected.Model.Development.IsNeutral && !(IsTimelapse ? selected.Model.TimelapseLightPollution ?? Timelapse.Processing.LightPollution : selected.Model.LightPollution ?? Advanced.LightPollution).Enabled) || corrected) { return null; }
        var source = RegionalDevelop.Apply(_codec.DecodeLinear(selected.FilePath, maximum), selected.Model.Development, PhotoDevelopMask(selected), CancellationToken.None);
        ApplyPhotoLightPollution(source, selected);
        var image = source.ToPixels();
        return _codec.ToBitmapSource(overlay ? TemporalTrailCleaner.Overlay(image, trails) : image);
    }

    public void ResetDevelop()
    {
        RecordUndoCheckpoint();
        ActiveDevelopment.Set(DevelopTarget, new() { CaptureTemperature = Develop.CaptureTemperature, TemperatureOrigin = Develop.TemperatureOrigin });
        OnPropertyChanged(nameof(Develop));
        DevelopChanged();
    }

    public async Task AutoDevelopAsync(bool whiteBalance)
    {
        if (IsBusy) { return; }
        var originalSettings = Develop;
        try
        {
            var source = await DevelopSourceAsync();
            if (source is null || !ReferenceEquals(originalSettings, Develop)) { return; }
            RecordUndoCheckpoint();
            if (whiteBalance)
            {
                var balance = BasicDevelop.EstimateWhiteBalance(source);
                SetDevelopBalance(balance.Red, balance.Blue);
            }
            else { BasicDevelop.AutoTone(source, Develop); }
            OnPropertyChanged(nameof(Develop));
            DevelopChanged();
        }
        catch (Exception ex) { _dialogs.ShowError(ex.Message); }
    }

    private void SetDevelopBalance(double red, double blue)
    {
        Develop.RedBalance = red;
        Develop.BlueBalance = blue;
        Develop.WhiteBalance = WhiteBalancePreset.Custom;
        Develop.Temperature = 0;
        Develop.KelvinTemperature = null;
        Develop.ReferenceTemperature = Develop.CaptureTemperature ?? ColorTemperature.Reference;
        Develop.Tint = 0;
    }

    private void DevelopWhiteBalanceChanged()
    {
        var preset = Develop.WhiteBalance;
        if (preset == WhiteBalancePreset.Custom) { return; }
        Develop.KelvinTemperature = null;
        Develop.ReferenceTemperature = Develop.CaptureTemperature ?? ColorTemperature.Reference;
        Develop.Temperature = Develop.Tint = 0;
        Develop.RedBalance = Develop.BlueBalance = 1;
        if (preset is not (WhiteBalancePreset.AsShot or WhiteBalancePreset.Auto))
        {
            Develop.KelvinTemperature = PresetKelvin(preset);
        }
        OnPropertyChanged(nameof(Develop));
        if (preset == WhiteBalancePreset.Auto) { _ = AutoDevelopAsync(true); }
    }

    private static double PresetKelvin(WhiteBalancePreset preset) => preset switch
    {
        WhiteBalancePreset.Daylight => 5500, WhiteBalancePreset.Cloudy => 6500,
        WhiteBalancePreset.Shade => 7500, WhiteBalancePreset.Tungsten => 2850,
        WhiteBalancePreset.Fluorescent => 4000, _ => 6000
    };

    public async Task PickDevelopWhiteBalanceAsync()
    {
        if (IsBusy) { return; }
        try
        {
            var source = await DevelopSourceAsync();
            if (source is null) { return; }
            var picker = new WhiteBalancePickerWindow(_codec.ToBitmapSource(source.ToPixels())) { Owner = Application.Current.MainWindow };
            if (picker.ShowDialog() != true) { return; }
            int x = Math.Clamp((int)(picker.Selected.X * source.Width), 0, source.Width - 1);
            int y = Math.Clamp((int)(picker.Selected.Y * source.Height), 0, source.Height - 1);
            double r = 0, g = 0, b = 0;
            for (int yy = Math.Max(0, y - 2); yy <= Math.Min(source.Height - 1, y + 2); yy++)
            {
                for (int xx = Math.Max(0, x - 2); xx <= Math.Min(source.Width - 1, x + 2); xx++)
                {
                    int k = (yy * source.Width + xx) * 3;
                    r += source.Data[k]; g += source.Data[k + 1]; b += source.Data[k + 2];
                }
            }
            RecordUndoCheckpoint();
            SetDevelopBalance(Math.Clamp(g / Math.Max(r, 1e-8), .1, 10), Math.Clamp(g / Math.Max(b, 1e-8), .1, 10));
            OnPropertyChanged(nameof(Develop));
            DevelopChanged();
        }
        catch (Exception ex) { _dialogs.ShowError(ex.Message); }
    }

    private async Task<LinearImage?> DevelopSourceAsync()
    {
        await _developSourceGate.WaitAsync(CancellationToken.None);
        try { return await ReadDevelopSourceAsync(); }
        finally { _developSourceGate.Release(); }
    }

    private async Task<LinearImage?> ReadDevelopSourceAsync()
    {
        var selected = SelectedFrame;
        if (selected is null) { return null; }
        if (selected == _finalFrame)
        {
            if (SelectedStackVersion is not null) { return ResizeDevelopSource(SelectedStackSource!); }
            if (CanUsePollutionStackPreview(selected)) { return _pollutionStackPreview; }
            if (_linearFinal is null)
            {
                // Rebuild an invalidated native linear result before editing.
                await StackFullResolutionAsync();
            }
            var final = _linearFinal;
            return final is null ? null : await Task.Run(() => ResizeDevelopSource(final), CancellationToken.None);
        }
        string path = selected.FilePath;
        var file = new FileInfo(path);
        string key = path + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
        if (_developPreviewSource is not null && _developPreviewKey == key) { return _developPreviewSource; }
        var image = await Task.Run(() => _codec.DecodeLinear(path, 1600), CancellationToken.None);
        _developPreviewSource = image;
        _developPreviewKey = key;
        return image;
    }

    private static LinearImage ResizeDevelopSource(LinearImage source)
    {
        double scale = Math.Min(1, 1600d / Math.Max(source.Width, source.Height));
        return source.Resample(Math.Max(1, (int)Math.Round(source.Width * scale)), Math.Max(1, (int)Math.Round(source.Height * scale)));
    }

    internal async Task RefreshDevelopPreviewAsync()
    {
        int request = ++_developRequest;
        var selected = SelectedFrame;
        try
        {
            await Task.Delay(180, CancellationToken.None);
            if (selected is null || !DevelopRequestCurrent(request, selected)) { return; }
            if (!selected.IsFinalImage)
            {
                await LoadSelectedPreviewAsync(selected);
                return;
            }
            var settings = JsonSerializer.Deserialize<DevelopLayers>(JsonSerializer.Serialize(ActiveDevelopment))!;
            var source = await FinalDevelopPreviewSourceAsync(selected);
            if (source is null) { return; }
            BitmapSource rendered;
            await _developRenderGate.WaitAsync(CancellationToken.None);
            try
            {
                if (!DevelopRequestCurrent(request, selected)) { return; }
                rendered = await Task.Run(() => _codec.ToBitmapSource(RegionalDevelop.Apply(source, settings, FinalMask, CancellationToken.None, FinalRegion).ToPixels()), CancellationToken.None);
            }
            finally { _developRenderGate.Release(); }
            if (!DevelopRequestCurrent(request, selected)) { return; }
            ++_previewRequest;
            _nativePreviewCache = null;
            _showingStackPreview = true;
            PreviewImage = rendered;
            PreviewPixelWidth = selected.Model.PixelWidth;
            _finalImage = rendered;
        }
        catch (Exception ex)
        {
            if (request == _developRequest) { _dialogs.ShowError(ex.Message); }
        }
    }

    private bool DevelopRequestCurrent(int request, FrameItemViewModel selected) => request == _developRequest && !IsBusy && ReferenceEquals(selected, SelectedFrame);
}


