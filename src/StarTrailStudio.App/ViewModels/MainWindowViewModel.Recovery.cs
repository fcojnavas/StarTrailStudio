using System.IO;
using System.Text.Json;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly DispatcherTimer _recoveryTimer = new() { Interval = TimeSpan.FromSeconds(3) };
    private string? _savedProjectState;
    private string? _lastRecoveryState;
    private bool _savingRecovery;
    public bool HasUnsavedChanges { get; private set; }
    public string WindowTitle => $"{ProjectName}{(HasUnsavedChanges ? " *" : "")} — StarTrail Studio";

    private void RefreshProjectState(string state)
    {
        bool wasDirty = HasUnsavedChanges;
        HasUnsavedChanges = _savedProjectState is not null && state != _savedProjectState;
        OnPropertyChanged(nameof(HasUnsavedChanges));
        OnPropertyChanged(nameof(WindowTitle));
        _recoveryTimer.Stop();
        if (HasUnsavedChanges || wasDirty) { _recoveryTimer.Start(); }
    }

    private void MarkProjectSaved(string? state = null)
    {
        _savedProjectState = state ?? CaptureUndoState().Json;
        RefreshProjectState(CaptureUndoState().Json);
    }

    internal async Task SaveRecoveryNowAsync()
    {
        if (_savingRecovery || IsBusy) { return; }
        _recoveryTimer.Stop();
        if (!HasUnsavedChanges)
        {
            await _projectSession.ClearRecoveryAsync();
            _lastRecoveryState = null;
            return;
        }
        string state = CaptureUndoState().Json;
        if (state == _lastRecoveryState) { return; }
        var snapshot = CreateSavedDocument();
        _savingRecovery = true;
        try
        {
            await _projectSession.SaveRecoveryAsync(snapshot, CancellationToken.None);
            _lastRecoveryState = state;
        }
        catch (Exception ex)
        {
            StatusText = GetResourceText("RecoverySaveFailed", "Recovery could not be saved.") + " " + ex.Message;
        }
        finally
        {
            _savingRecovery = false;
            if (HasUnsavedChanges) { _recoveryTimer.Start(); }
        }
    }

    private async Task<bool> ConfirmProjectReplacementAsync()
    {
        FlushPendingUndo();
        RefreshProjectState(CaptureUndoState().Json);
        if (!HasUnsavedChanges) { return true; }
        switch (_dialogs.ConfirmUnsavedChanges())
        {
            case UnsavedProjectChoice.Discard: return true;
            case UnsavedProjectChoice.Save:
                await SaveProjectAsync();
                return !HasUnsavedChanges;
            default: return false;
        }
    }

    public async Task<bool> RequestCloseAsync()
    {
        if (IsBusy || EditingDevelopMask is not null)
        {
            StatusText = GetResourceText("FinishBeforeClosing", "Finish or cancel the current operation before closing.");
            return false;
        }
        if (!await ConfirmProjectReplacementAsync()) { return false; }
        _recoveryTimer.Stop();
        await _projectSession.ClearRecoveryAsync();
        return true;
    }

    public async Task OfferRecoveryAsync()
    {
        if (!File.Exists(_projectSession.RecoveryPath) || !_dialogs.ConfirmRecovery()) { return; }
        await OpenProjectFileAsync(_projectSession.RecoveryPath);
    }
}
