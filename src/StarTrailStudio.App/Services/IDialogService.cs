namespace StarTrailStudio.App.Services;

public enum UnsavedProjectChoice { Save, Discard, Cancel }

public interface IDialogService
{
    string[] SelectImages();
    string? SelectFolder();
    string? SelectProjectToOpen();
    string? SelectProjectToSave(string projectName);
    ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths);
    bool ConfirmNewProject();
    UnsavedProjectChoice ConfirmUnsavedChanges() => ConfirmNewProject() ? UnsavedProjectChoice.Discard : UnsavedProjectChoice.Cancel;
    bool ConfirmRecovery() => false;
    void ShowError(string message);
}
