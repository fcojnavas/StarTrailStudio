using System.Windows;
using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private bool? _editingPollutionVideo;
    public bool IsEditingLightPollutionMask => _editingPollutionVideo.HasValue;
    private bool _synchronizePollutionAutomatically;
    private FrameItemViewModel? _pollutionEditingFrame;
    private LightPollutionSettings? _pollutionEditingSettings, _pollutionInherited;
    private bool _pollutionEditingVideo;
    public bool SynchronizePollutionAutomatically
    {
        get => _synchronizePollutionAutomatically;
        set
        {
            if (!CanEditPhotoSettings || !SetProperty(ref _synchronizePollutionAutomatically, value)) { return; }
            if (value) { LightPollutionChanged(); }
        }
    }
    public LightPollutionSettings ActiveLightPollution => PollutionSettings(IsTimelapse);
    private static LightPollutionSettings CopyPollution(LightPollutionSettings settings) => JsonSerializer.Deserialize<LightPollutionSettings>(JsonSerializer.Serialize(settings))!;
    private void LightPollutionChanged(bool copyMask = true)
    {
        if (SelectedFrame is { IsFinalImage: false } source)
        {
            var settings = ActiveLightPollution;
            if (IsTimelapse) { source.Model.TimelapseLightPollution = settings; }
            else { source.Model.LightPollution = settings; }
        }
        if (SynchronizePollutionAutomatically && SelectedFrame is { IsFinalImage: false } active)
        {
            foreach (var frame in Frames.Where(f => !f.IsFinalImage && f.IsIncluded && f != active).Select(f => f.Model))
            {
                var copy = PollutionForSynchronization(frame, copyMask);
                if (IsTimelapse) { frame.TimelapseLightPollution = copy; }
                else { frame.LightPollution = copy; }
            }
        }
        InvalidatePhotoDevelopment();
        InvalidateVideoPreview();
        QueueUndoCheckpoint();
        NotifySettingsIndicators();
        QueueLightPollutionPreview();
    }

    private LightPollutionSettings PollutionForSynchronization(ImageFrame frame, bool copyMask)
    {
        var copy = CopyPollution(ActiveLightPollution);
        if (copyMask) { return copy; }
        var destination = IsTimelapse ? frame.TimelapseLightPollution ?? Timelapse.Processing.LightPollution : frame.LightPollution ?? Advanced.LightPollution;
        copy.Mask = CopyDevelopMask(destination.Mask);
        copy.Mask.Feather = ActiveLightPollution.Mask.Feather;
        return copy;
    }

    public async Task ReviewLightPollutionAsync(bool video, bool detectAgain)
    {
        if (IsBusy || GetIncludedPaths().Length == 0) { return; }
        int request = BeginLightPollutionReview(video);
        var image = await ReadLightPollutionReferenceAsync();
        if (image is null || request != _maskRequest) { return; }
        var settings = PollutionSettings(video);
        try
        {
            var mask = detectAgain || !settings.Mask.IsDefined
                ? await Task.Run(() => AutomaticSkyMask.Detect(image, CancellationToken.None), CancellationToken.None)
                : CopyDevelopMask(settings.Mask);
            if (request != _maskRequest) { return; }
            mask.Feather = settings.Mask.Feather;
            ++_previewRequest;
            ClearVideoPreview();
            PreviewPixelWidth = SelectedFrame is { Model.PixelWidth: > 0 } frame ? frame.Model.PixelWidth : image.Width;
            PreviewImage = _codec.ToBitmapSource(image.ToPixels());
            _editingPollutionVideo = video;
            EditingDevelopMask = mask;
            StatusText = StudioLanguage == "es"
                ? "Revisa la máscara de contaminación lumínica y acepta o descarta los cambios."
                : "Review the light pollution mask and apply or discard changes.";
        }
        catch (Exception ex) { _dialogs.ShowError(ex.Message); }
    }

    private int BeginLightPollutionReview(bool video)
    {
        if (_editingPollutionVideo != video) { CancelDevelopSelection(); }
        string path = SelectedFrame is { IsFinalImage: false } selected ? selected.FilePath : GetIncludedPaths()[0];
        SelectedFrame = Frames.FirstOrDefault(frame => frame.FilePath == path);
        return ++_maskRequest;
    }

    private void AcceptLightPollutionSelection(bool video)
    {
        if (IsBusy || EditingDevelopMask is not { IsDefined: true } mask) { return; }
        RecordUndoCheckpoint();
        PollutionSettings(video).Mask = CopyDevelopMask(mask);
        CancelDevelopSelection();
        LightPollutionChanged();
    }

    public async Task PreviewLightPollutionAsync(bool video)
    {
        var image = await ReadLightPollutionReferenceAsync();
        if (image is null)
        {
            return;
        }
        try
        {
            var settings = PollutionSettings(video);
            var reference = SelectedFrame is { IsFinalImage: false } selected ? selected : Frames.First(frame => frame.FilePath == GetIncludedPaths()[0]);
            image = RegionalDevelop.Apply(image, reference.Model.Development, PhotoDevelopMask(reference), CancellationToken.None);
            var corrected = image.Copy();
            var referenceFrame = PollutionReferenceFrame(reference);
            var correctionReference = referenceFrame == reference ? image : RegionalDevelop.Apply(_codec.DecodeLinear(referenceFrame.FilePath, 1200), referenceFrame.Model.Development, PhotoDevelopMask(referenceFrame), CancellationToken.None);
            new LightPollutionCorrection(correctionReference, settings, CancellationToken.None).Apply(corrected, CancellationToken.None);
            var preview = new LightPollutionPreviewWindow(_codec.ToBitmapSource(image.ToPixels()), _codec.ToBitmapSource(corrected.ToPixels()))
            {
                Owner = Application.Current.MainWindow
            };
            preview.ShowDialog();
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
        }
    }

    private FrameItemViewModel PollutionReferenceFrame(FrameItemViewModel selected)
    {
        var saved = IsTimelapse ? selected.Model.TimelapseLightPollution : selected.Model.LightPollution;
        if (saved is not null) { return selected; }
        string path = GetIncludedPaths().FirstOrDefault() ?? selected.FilePath;
        return Frames.First(f => f.FilePath == path);
    }

    private LightPollutionSettings PollutionSettings(bool video)
    {
        var inherited = video ? Timelapse.Processing.LightPollution : Advanced.LightPollution;
        if (SelectedFrame is not { IsFinalImage: false } frame) { return inherited; }
        if ((video ? frame.Model.TimelapseLightPollution : frame.Model.LightPollution) is { } saved) { return saved; }
        return InheritedPhotoPollution(frame, video, inherited);
    }

    private LightPollutionSettings InheritedPhotoPollution(FrameItemViewModel frame, bool video, LightPollutionSettings inherited)
    {
        if (_pollutionEditingSettings is null || _pollutionEditingFrame != frame || _pollutionEditingVideo != video || !ReferenceEquals(_pollutionInherited, inherited))
        {
            _pollutionEditingFrame = frame;
            _pollutionEditingVideo = video;
            _pollutionInherited = inherited;
            _pollutionEditingSettings = CopyPollution(inherited);
        }
        return _pollutionEditingSettings;
    }

    private async Task<LinearImage?> ReadLightPollutionReferenceAsync()
    {
        if (IsBusy || GetIncludedPaths().Length == 0)
        {
            return null;
        }
        string path = SelectedFrame is { IsFinalImage: false } selected ? selected.FilePath : GetIncludedPaths()[0];
        IsBusy = true;
        try
        {
            return await Task.Run(() => _codec.DecodeLinear(path, 1200), CancellationToken.None);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
            return null;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
