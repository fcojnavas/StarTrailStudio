using System.Text.Json;
using System.Windows.Threading;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    // Metadata only: never retain decoded images or modify source files.
    private sealed record UndoState(string Json, FrameItemViewModel[] Frames, FrameItemViewModel? Active, DevelopTarget Target);
    private readonly List<UndoState> _undoHistory = [];
    private UndoState? _undoState;
    private bool _restoringUndo;
    private DispatcherOperation? _undoCheckpoint;
    private readonly DispatcherTimer _undoGestureTimer = new() { Interval = TimeSpan.FromMilliseconds(100) };
    private bool HasPendingUndo => _undoCheckpoint?.Status == DispatcherOperationStatus.Pending || _undoGestureTimer.IsEnabled;
    public RelayCommand UndoCommand { get; }

    private UndoState CaptureUndoState()
    {
        var document = CreateDocument();
        // Project identity and save timestamps are not edits.
        var editable = new ProjectDocument
        {
            Name = "", CreatedAt = DateTimeOffset.UnixEpoch, ModifiedAt = DateTimeOffset.UnixEpoch,
            Frames = document.Frames, Stacking = document.Stacking, Timelapse = Timelapse, StackVersions = document.StackVersions,
            Advanced = Advanced, Sky = Sky, Development = _finalDevelopment, Develop = _finalDevelopment.Full
        };
        return new(JsonSerializer.Serialize(editable), Frames.ToArray(), SelectedFrame, DevelopTarget);
    }

    internal void ResetUndoHistory()
    {
        _undoCheckpoint?.Abort();
        _undoCheckpoint = null;
        _undoGestureTimer.Stop();
        _undoHistory.Clear();
        _undoState = CaptureUndoState();
        UndoCommand.NotifyCanExecuteChanged();
    }

    private void FlushPendingUndo()
    {
        if (HasPendingUndo) { RecordUndoCheckpoint(); }
    }

    private void UpdateUndoContext(FrameItemViewModel? frame, DevelopTarget target)
    {
        if (!_restoringUndo && !IsBusy && _undoState is not null) { _undoState = _undoState with { Active = frame, Target = target }; }
    }

    private void QueueUndoCheckpoint()
    {
        if (_restoringUndo || IsBusy || _undoState is null) { return; }
        if (!HasPendingUndo)
        {
            // Let dependent setters and bindings finish as one action.
            _undoCheckpoint = Dispatcher.CurrentDispatcher.BeginInvoke(FinishUndoGesture, DispatcherPriority.Background);
        }
        UndoCommand.NotifyCanExecuteChanged();
    }

    private void FinishUndoGesture()
    {
        if (System.Windows.Input.Mouse.LeftButton == System.Windows.Input.MouseButtonState.Pressed)
        {
            _undoGestureTimer.Start();
            return;
        }
        RecordUndoCheckpoint();
    }

    internal void RecordUndoCheckpoint()
    {
        _undoCheckpoint?.Abort();
        _undoCheckpoint = null;
        _undoGestureTimer.Stop();
        if (_restoringUndo || IsBusy || _undoState is null) { return; }
        var current = CaptureUndoState();
        if (current.Json != _undoState.Json)
        {
            _undoHistory.Add(_undoState);
            if (_undoHistory.Count > 50) { _undoHistory.RemoveAt(0); }
        }
        _undoState = current;
        RefreshProjectState(current.Json);
        UndoCommand.NotifyCanExecuteChanged();
    }

    private bool CanUndo() => !IsBusy && EditingDevelopMask is null &&
        (_undoHistory.Count > 0 || HasPendingUndo);

    private void Undo()
    {
        if (IsBusy || EditingDevelopMask is not null) { return; }
        RecordUndoCheckpoint();
        if (_undoHistory.Count == 0) { return; }
        var state = _undoHistory[^1];
        var document = JsonSerializer.Deserialize<ProjectDocument>(state.Json)!;
        var current = CreateDocument();
        bool inputChanged = JsonSerializer.Serialize(new { current.Frames, current.Stacking, current.Advanced, current.Sky }) !=
            JsonSerializer.Serialize(new { document.Frames, document.Stacking, document.Advanced, document.Sky });
        _restoringUndo = true;
        try
        {
            CancelDevelopSelection();
            ++_previewRequest;
            ++_developRequest;
            _nativePreviewCache = null;
            _developPreviewSource = null;
            _developPreviewKey = null;
            if (inputChanged)
            {
                InvalidatePhotoDevelopment();
                _reconstructed = null;
                _finalImage = null;
                _showingStackPreview = false;
            }
            RestoreUndoFrames(state, document);
            Timelapse = document.Timelapse;
            Advanced = document.Advanced;
            Sky = document.Sky;
            _finalDevelopment = document.GetDevelopment();
            foreach (var saved in document.StackVersions)
            {
                var version = _stackVersions.Select(f => f.StackVersion!).FirstOrDefault(v => v.Id == saved.Id);
                if (version is not null) { version.Development = saved.Development; version.Mask = saved.Mask; }
            }
            RestoreUndoStacking(document.Stacking);
            ClearVideoPreview();
            SelectedPhotos.RemoveAll(f => !Frames.Contains(f));
            RestoreUndoSelection(state);
            DevelopTarget = state.Target;
            foreach (string property in new[] { nameof(Timelapse), nameof(Advanced), nameof(Sky), nameof(Develop), nameof(DevelopTarget), nameof(CanAdjustDevelop), nameof(TimelapseSummary), nameof(HasFrames) }) { OnPropertyChanged(property); }
            RefreshTrailList();
            RefreshDimensions();
            NotifyDevelopSelection();
            NotifySettingsIndicators();
            if (SelectedFrame is null) { PreviewImage = null; PreviewPixelWidth = 0; }
            else { _ = RefreshDevelopPreviewAsync(); }
            StatusText = GetResourceText(inputChanged ? "UndoRestack" : "UndoApplied", "Change undone.");
            _undoHistory.RemoveAt(_undoHistory.Count - 1);
            _undoState = CaptureUndoState();
        }
        finally
        {
            _restoringUndo = false;
            RefreshProjectState(CaptureUndoState().Json);
            NotifyCommandStates();
        }
    }

    private void RestoreUndoFrames(UndoState state, ProjectDocument document)
    {
        // Retain view model identities so list selection and subscriptions stay valid.
        foreach (var frame in Frames.Except(state.Frames).ToArray()) { Frames.Remove(frame); }
        for (int i = 0; i < state.Frames.Length; i++)
        {
            var frame = state.Frames[i];
            var saved = document.Frames[i];
            if (!Frames.Contains(frame)) { Frames.Insert(i, frame); }
            else if (Frames.IndexOf(frame) != i) { Frames.Move(Frames.IndexOf(frame), i); }
            frame.IsIncluded = saved.IsIncluded;
            frame.Model.State = saved.State;
            frame.Model.Development = saved.Development;
            frame.Model.DevelopMask = saved.DevelopMask;
            frame.Model.LightPollution = saved.LightPollution;
            frame.Model.TimelapseLightPollution = saved.TimelapseLightPollution;
            frame.Model.Trails = saved.Trails;
            frame.Model.TrailsAnalyzed = saved.TrailsAnalyzed;
            frame.Model.StarsAnalyzed = saved.StarsAnalyzed;
            frame.Model.StarAnalysisVersion = saved.StarAnalysisVersion;
            frame.Model.TrailPreviousPath = saved.TrailPreviousPath;
            frame.Model.TrailNextPath = saved.TrailNextPath;
            frame.RefreshAnalysis();
        }
    }

    private void RestoreUndoStacking(StackingSettings settings)
    {
        GroundMethod = settings.GroundMethod ?? (Advanced.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);
        RestoreRegionalStacking(settings);
        AlignFrames = settings.AlignFrames;
        CropToCommonArea = settings.CropToCommonArea;
        ReverseOrder = settings.ReverseOrder;
        FillGaps = settings.FillGaps;
        CometEnabled = settings.CometEnabled;
        CometBothEnds = settings.CometBothEnds;
        CometLength = settings.CometLength;
        CumulativeEnabled = settings.CumulativeEnabled;
        CumulativeDirectory = settings.CumulativeDirectory;
        CumulativeFormat = settings.CumulativeFormat;
        CumulativeEvery = settings.CumulativeEvery;
        RemoveNonStellarTrails = settings.RemoveNonStellarTrails;
        UseEndpointsAsReferences = settings.UseEndpointsAsReferences;
        _trailSelection.RemoveStars = settings.RemoveStars;
        _trailSelection.RemoveAircraft = settings.RemoveAircraft;
        _trailSelection.RemoveSatellites = settings.RemoveSatellites;
        _trailSelection.RemoveAsteroids = settings.RemoveAsteroids;
        _trailSelection.RemoveUnknownTrails = settings.RemoveUnknownTrails;
    }

    private void RestoreUndoSelection(UndoState state)
    {
        if (state.Active is { IsFinalImage: false } && Frames.Contains(state.Active)) { SelectedFrame = state.Active; }
        else if (state.Active?.IsFinalImage == true && _stackVersions.Contains(state.Active)) { SelectedFrame = state.Active; ShowFinalImage(); }
        else if (SelectedFrame is null || SelectedFrame.IsFinalImage || !Frames.Contains(SelectedFrame)) { SelectedFrame = Frames.FirstOrDefault(); }
    }
}
