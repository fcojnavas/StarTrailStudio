using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private bool _isEditingStackingMask;
    public bool IsEditingStackingMask
    {
        get => _isEditingStackingMask;
        private set => SetProperty(ref _isEditingStackingMask, value);
    }

    public async Task BeginStackingSelectionAsync(bool detectAgain = false)
    {
        if (!CanDefineStackingMask || IsTimelapse) { return; }
        var frame = Frames.FirstOrDefault(f => f.IsIncluded && !f.IsFinalImage);
        if (frame is null) { return; }
        SelectedFrame = frame;
        CancelDevelopSelection();
        IsEditingStackingMask = true;
        int request = ++_maskRequest;
        try
        {
            var proposal = await ProposeStackingMaskAsync(frame, detectAgain);
            if (!StackingMaskRequestCurrent(request, frame)) { return; }
            EditingDevelopMask = proposal;
            StatusText = GetResourceText("StackMaskReview", "Review the stacking sky mask in the viewer.");
        }
        catch (Exception ex)
        {
            if (request != _maskRequest) { return; }
            CancelDevelopSelection();
            _dialogs.ShowError(ex.Message);
        }
    }

    private bool StackingMaskRequestCurrent(int request, FrameItemViewModel frame)
        => request == _maskRequest && IsEditingStackingMask && SelectedFrame == frame && !IsBusy;

    private Task<SkyMask> ProposeStackingMaskAsync(FrameItemViewModel frame, bool detectAgain)
    {
        var initial = Sky.IsDefined ? Sky : PhotoDevelopMask(frame);
        if (initial.IsDefined && !detectAgain) { return Task.FromResult(CopyDevelopMask(initial)); }
        return Task.Run(() => AutomaticSkyMask.Detect(_codec.DecodeLinear(frame.FilePath, 1600), CancellationToken.None), CancellationToken.None);
    }

    private void AcceptStackingSelection()
    {
        if (IsBusy || EditingDevelopMask is not { IsDefined: true } mask) { return; }
        RecordUndoCheckpoint();
        ApplyStackingMask(CopyDevelopMask(mask));
        CancelDevelopSelection();
        DevelopChanged();
        StatusText = GetResourceText("StackMaskApplied", "Stacking mask saved. Stack again to apply it to the result.");
    }

    private void ApplyStackingMask(SkyMask mask)
    {
        Sky = mask;
        NotifyRegionalStacking();
        OnPropertyChanged(nameof(Sky));
        StudioChanged();
    }
}
