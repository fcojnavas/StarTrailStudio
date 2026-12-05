using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private GroundStackingMethod _skyMethod;
    private string _referenceFramePath = "";
    public GroundStackingMethod SkyMethod
    {
        get => _skyMethod;
        set
        {
            if (!Enum.IsDefined(value)) { throw new ArgumentOutOfRangeException(nameof(value)); }
            if (!SetProperty(ref _skyMethod, value)) { return; }
            InvalidatePhotoDevelopment();
            NotifyRegionalStacking();
            if (_showingStackPreview) { StatusText = GetResourceText("StackOptionsChanged", "Stack again to apply the changed options."); }
        }
    }
    private bool CanDefineStackingMask => CanEdit && HasFrames;
    private bool CanStackRegions()
    {
        if (IsTimelapse) { return CanGenerateVideo; }
        int count = GetIncludedPaths().Length;
        return !IsBusy && !HasMixedIncludedDimensions && (count > 1 || UsesReferenceFrame && count == 1);
    }
    private void CaptureRegionalReference()
    {
        if (SelectedFrame is { IsFinalImage: false } frame) { ReferenceFramePath = frame.FilePath; }
    }
    private void RememberRegionalReference(FrameItemViewModel? frame)
    {
        if (frame is { IsFinalImage: false } && !_restoringUndo && (!IsBusy || _isImporting)) { ReferenceFramePath = frame.FilePath; }
    }
    public bool CanUseSkyTrailEffects => SkyMethod == GroundStackingMethod.Lighten;
    public bool UsesReferenceFrame => SkyMethod == GroundStackingMethod.SingleFrame || GroundMethod == GroundStackingMethod.SingleFrame;
    public string ReferenceFramePath
    {
        get => _referenceFramePath;
        private set
        {
            if (!SetProperty(ref _referenceFramePath, value)) { return; }
            OnPropertyChanged(nameof(ReferenceFrameName));
            if (UsesReferenceFrame) { QueueUndoCheckpoint(); }
        }
    }
    public string ReferenceFrameName => string.IsNullOrEmpty(ReferenceFramePath) ? GetResourceText("StackReferenceMissing", "Select an original photo") : Path.GetFileName(ReferenceFramePath);
    public string RegionMaskStatus
    {
        get
        {
            if (Sky.IsDefined) { return GetResourceText("StackMaskDefined", "Sky mask defined"); }
            return GetResourceText(SkyMethod == GroundMethod ? "StackMaskNotNeeded" : "StackMaskMissing", "Sky mask");
        }
    }
    public bool ImprovedSkyStacking
    {
        get => Advanced.Improved;
        set
        {
            if (Advanced.Improved == value) { return; }
            Advanced.Improved = value;
            OnPropertyChanged();
            StudioChanged("Advanced.Improved");
        }
    }
    public RelayCommand EditStackingMaskCommand { get; }

    private void NotifyRegionalStacking()
    {
        foreach (string property in new[] { nameof(CanUseSkyTrailEffects), nameof(UsesReferenceFrame), nameof(ReferenceFrameName), nameof(RegionMaskStatus), nameof(ImprovedSkyStacking) }) { OnPropertyChanged(property); }
        StackCommand?.NotifyCanExecuteChanged();
    }

    private void RestoreRegionalStacking(StackingSettings settings)
    {
        SkyMethod = settings.SkyMethod;
        ReferenceFramePath = settings.ReferenceFramePath;
        NotifyRegionalStacking();
    }

    private async Task EnsureRegionalMaskAsync(string[] paths, CancellationToken token)
    {
        if (Sky.IsDefined || SkyMethod == GroundMethod) { return; }
        StatusText = GetResourceText("StackMaskDetecting", "Detecting sky and ground…");
        var frame = Frames.First(f => string.Equals(f.FilePath, paths[0], StringComparison.OrdinalIgnoreCase));
        if (PhotoDevelopMask(frame).IsDefined)
        {
            ApplyStackingMask(CopyDevelopMask(PhotoDevelopMask(frame)));
            return;
        }
        double feather = Sky.Feather;
        // Match photo-region detection: bound analysis cost; the contour uses normalized coordinates.
        var mask = await Task.Run(() => AutomaticSkyMask.Detect(_codec.DecodeLinear(paths[0], 1600), token), token);
        token.ThrowIfCancellationRequested();
        mask.Feather = feather;
        Sky = mask;
        OnPropertyChanged(nameof(Sky));
        StudioChanged();
    }

    private static void ValidateRegionalStacking(ProjectDocument document)
    {
        var settings = document.Stacking;
        if (settings.UsesReference && (!File.Exists(settings.ReferenceFramePath) || !document.Frames.Any(f => string.Equals(f.FilePath, settings.ReferenceFramePath, StringComparison.OrdinalIgnoreCase))))
        {
            throw new InvalidOperationException(GetResourceText("StackReferenceRequired", "Select an original reference photo before stacking."));
        }
    }

    private (FramePipeline Pipeline, string[] Paths) CreateRegionalPipeline(string[] paths, ImageFrame[]? corrections, ProjectDocument document, StillStackProgressReporter progress, CancellationToken token)
    {
        string[] preparedPaths = paths;
        if (document.Stacking.UsesReference && !paths.Contains(document.Stacking.ReferenceFramePath, StringComparer.OrdinalIgnoreCase)) { preparedPaths = [.. paths, document.Stacking.ReferenceFramePath]; }
        progress.PreparedPaths(preparedPaths);
        _stillStackCache.Prepare(preparedPaths, corrections, document, paths.Length);
        var pipeline = new FramePipeline(_codec, preparedPaths, corrections,
            new FramePreparation(document.Stacking.AlignFrames, null, document.Advanced.CadenceSeconds, paths.Length, _stillStackCache.Preparation), token,
            progress.Read, _stillStackCache.Frames);
        _stillStackCache.Preparation = pipeline.PreparedState;
        progress.Prepared(pipeline.Width);
        return (pipeline, preparedPaths);
    }

    private Func<int[], LinearStackingReuse>? StillReuseFor(CumulativeOutput? output, ProjectDocument document, string[] preparedPaths, CancellationToken token)
        => output is null ? order => _stillStackCache.Reuse(document, preparedPaths, order, token) : null;

    private object? RegionalReferenceSignature()
    {
        if (!UsesReferenceFrame || !File.Exists(ReferenceFramePath)) { return null; }
        var file = new FileInfo(ReferenceFramePath);
        return new { file.FullName, file.Length, file.LastWriteTimeUtc, Frame = Frames.FirstOrDefault(f => string.Equals(f.FilePath, ReferenceFramePath, StringComparison.OrdinalIgnoreCase))?.Model };
    }
}
