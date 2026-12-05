using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private int _maskRequest;
    private SkyMask? _editingDevelopMask;
    public SkyMask? EditingDevelopMask
    {
        get => _editingDevelopMask;
        private set
        {
            _editingDevelopMask = value;
            UndoCommand?.NotifyCanExecuteChanged();
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
            OnPropertyChanged();
            NotifyDevelopSelection();
            OnPropertyChanged(nameof(CanAdjustDevelop));
        }
    }
    public bool CanAdjustDevelop => !IsBusy && EditingDevelopMask is null && (DevelopTarget == DevelopTarget.Full || ActiveDevelopMask.IsDefined);
    public bool ApplyDevelopMaskToAll { get; set; }
    public bool DetectDevelopMaskPerPhoto { get; set; }
    public string DevelopRegionName => (StudioLanguage == "es", DevelopTarget) switch
    {
        (true, DevelopTarget.Sky) => "Cielo", (true, DevelopTarget.Ground) => "Suelo", (true, _) => "Imagen completa",
        (false, DevelopTarget.Sky) => "Sky", (false, DevelopTarget.Ground) => "Ground", _ => "Whole image"
    };

    private SkyMask ActiveDevelopMask => SelectedFrame is { IsFinalImage: false } frame ? PhotoDevelopMask(frame) : FinalMask;
    private SkyMask PhotoDevelopMask(FrameItemViewModel frame) => frame.Model.DevelopMask ?? Sky;
    internal static SkyMask CopyDevelopMask(SkyMask mask) => JsonSerializer.Deserialize<SkyMask>(JsonSerializer.Serialize(mask))!;
    private bool MaskRequestMatches(int request, FrameItemViewModel frame, DevelopTarget target) => request == _maskRequest && frame == SelectedFrame && target == DevelopTarget;
    private bool MaskRequestCurrent(int request, FrameItemViewModel frame, DevelopTarget target) => MaskRequestMatches(request, frame, target) && !IsBusy;

    public async Task BeginDevelopSelectionAsync(bool detectAgain = false)
    {
        if (IsBusy || SelectedFrame is not { } frame || DevelopTarget == DevelopTarget.Full) { return; }
        int request = ++_maskRequest;
        var target = DevelopTarget;
        try
        {
            var proposal = await ProposeDevelopMaskAsync(detectAgain);
            if (proposal is null || !MaskRequestCurrent(request, frame, target)) { return; }
            EditingDevelopMask = proposal;
            StatusText = StudioLanguage == "es" ? "Revisa la selección y acepta o descarta los cambios. El color marca la zona activa." : "Review the selection and apply or discard changes. Color marks the active region.";
        }
        catch (Exception ex) { if (request == _maskRequest) { _dialogs.ShowError(ex.Message); } }
    }

    private async Task<SkyMask?> ProposeDevelopMaskAsync(bool detectAgain)
    {
        if (ActiveDevelopMask.IsDefined && !detectAgain) { return MapFinalDevelopMask(CopyDevelopMask(ActiveDevelopMask), false); }
        var source = await DevelopSourceAsync();
        return source is null ? null : await Task.Run(() => AutomaticSkyMask.Detect(source, CancellationToken.None), CancellationToken.None);
    }

    public async Task AcceptDevelopSelectionAsync()
    {
        if (IsEditingStackingMask) { AcceptStackingSelection(); return; }
        if (_editingPollutionVideo is { } video) { AcceptLightPollutionSelection(video); return; }
        if (IsBusy || EditingDevelopMask is not { IsDefined: true } mask || SelectedFrame is not { } active) { return; }
        int request = _maskRequest;
        var target = DevelopTarget;
        _operationCancellation = new CancellationTokenSource();
        var token = _operationCancellation.Token;
        IsBusy = true;
        IsProgressIndeterminate = false;
        bool applied = false;
        try
        {
            var approved = MapFinalDevelopMask(CopyDevelopMask(mask), true);
            var results = await PrepareDevelopMasksAsync(active, approved, request, target, token);
            token.ThrowIfCancellationRequested();
            if (results is null || !MaskRequestMatches(request, active, target))
            {
                StatusText = GetResourceText("Cancelled", "Operation cancelled");
                return;
            }
            CommitDevelopMasks(results);
            CancelDevelopSelection();
            ProgressValue = 100;
            applied = true;
            StatusText = string.Format(GetResourceText("DevelopMasksAppliedFormat", "Selection applied to {0} photos. Adjust {1} and copy its settings to checked photos."), results.Count, DevelopRegionName);
        }
        catch (OperationCanceledException) { StatusText = GetResourceText("Cancelled", "Operation cancelled"); }
        catch (Exception ex)
        {
            StatusText = GetResourceText("DevelopMasksFailed", "The selections could not be applied. Approved masks are unchanged.");
            _dialogs.ShowError(ex.Message);
        }
        finally
        {
            _operationCancellation.Dispose();
            _operationCancellation = null;
            IsBusy = false;
        }
        if (applied) { DevelopChanged(); }
    }

    private async Task<List<(FrameItemViewModel Frame, SkyMask Mask)>?> PrepareDevelopMasksAsync(FrameItemViewModel active, SkyMask mask, int request, DevelopTarget target, CancellationToken token)
    {
        // Prepare all results before committing, so a failed detection leaves approved masks intact.
        var results = new List<(FrameItemViewModel Frame, SkyMask Mask)> { (active, mask) };
        var frames = ApplyDevelopMaskToAll ? Frames.Where(f => !f.IsFinalImage && f != active).ToArray() : [];
        bool detectEach = ApplyDevelopMaskToAll && DetectDevelopMaskPerPhoto;
        int total = frames.Length + 1;
        ReportDevelopMaskProgress(detectEach, 1, total, active.FilePath);
        ProgressValue = 100d / total;
        foreach (var frame in frames)
        {
            token.ThrowIfCancellationRequested();
            ReportDevelopMaskProgress(detectEach, results.Count + 1, total, frame.FilePath);
            var copy = await Task.Run(() => detectEach ? DetectDevelopMask(frame, token) : CopyDevelopMask(mask), token);
            token.ThrowIfCancellationRequested();
            if (!MaskRequestMatches(request, active, target)) { return null; }
            results.Add((frame, copy));
            ProgressValue = results.Count * 100d / total;
        }
        return results;
    }

    private SkyMask DetectDevelopMask(FrameItemViewModel frame, CancellationToken token)
    {
        var source = _codec.DecodeLinear(frame.FilePath, 1600);
        token.ThrowIfCancellationRequested();
        return AutomaticSkyMask.Detect(source, token);
    }

    private void ReportDevelopMaskProgress(bool detectEach, int index, int total, string path)
    {
        string format = detectEach
            ? GetResourceText("DetectingDevelopMasksFormat", "Detecting masks · Photo {0}/{1} · {2}")
            : GetResourceText("ApplyingDevelopMasksFormat", "Applying selection · Photo {0}/{1} · {2}");
        StatusText = string.Format(format, index, total, System.IO.Path.GetFileName(path));
    }

    private void CommitDevelopMasks(List<(FrameItemViewModel Frame, SkyMask Mask)> results)
    {
        foreach (var result in results)
        {
            if (result.Frame.StackVersion is { } version) { version.Mask = result.Mask; }
            else if (result.Frame.IsFinalImage) { Sky = result.Mask; OnPropertyChanged(nameof(Sky)); }
            else { result.Frame.Model.DevelopMask = result.Mask; }
        }
    }

    private SkyMask MapFinalDevelopMask(SkyMask mask, bool toReference)
    {
        if (SelectedFrame?.IsFinalImage != true || FinalRegion is not { } region) { return mask; }
        ImagePoint Map(ImagePoint p) => toReference ? new(region.X + p.X * region.Width, region.Y + p.Y * region.Height) : new((p.X - region.X) / region.Width, (p.Y - region.Y) / region.Height);
        // Brush radii are fractions of the shorter image dimension, including cropped results.
        double width = Math.Max(1, PreviewPixelWidth), height = width * (PreviewImage?.PixelHeight ?? 1) / (double)(PreviewImage?.PixelWidth ?? 1);
        double radiusScale = Math.Min(width, height) / Math.Min(width / region.Width, height / region.Height);
        if (!toReference) { radiusScale = 1 / radiusScale; }
        mask.Polygon = mask.Polygon.Select(Map).ToList();
        mask.Strokes = mask.Strokes.Select(s => new MaskStroke(s.Points.Select(Map).ToList(), s.Radius * radiusScale, s.Erase)).ToList();
        mask.Feather *= radiusScale;
        return mask;
    }

    public void CancelDevelopSelection()
    {
        ++_maskRequest;
        bool pollution = IsEditingLightPollutionMask;
        _editingPollutionVideo = null;
        IsEditingStackingMask = false;
        EditingDevelopMask = null;
        if (pollution) { QueueLightPollutionPreview(); }
    }

    public void DiscardDevelopSelection()
    {
        if (IsEditingLightPollutionMask || IsEditingStackingMask) { CancelDevelopSelection(); return; }
        CancelDevelopSelection();
        if (!ActiveDevelopMask.IsDefined)
        {
            DevelopTarget = DevelopTarget.Full;
            OnPropertyChanged(nameof(DevelopTarget));
            OnPropertyChanged(nameof(Develop));
            OnPropertyChanged(nameof(CanAdjustDevelop));
        }
    }
}
