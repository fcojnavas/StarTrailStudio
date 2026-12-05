using System.IO;
using Microsoft.Win32;
using System.Windows;

namespace StarTrailStudio.App.Services;

public sealed class DialogService : IDialogService
{
    private string? _lastExportDirectory;
    private ImageExportFormat _lastExportFormat = ImageExportFormat.Jpeg;
    private int _lastJpegQuality = 90;
    public string[] SelectImages()
    {
        return ImageSelectionDialog.SelectImages();
    }

    public string? SelectFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Multiselect = false,
            Title = "StarTrail Studio"
        };
        return dialog.ShowDialog() == true ? dialog.FolderName : null;
    }

    public string? SelectProjectToOpen()
    {
        var dialog = new OpenFileDialog
        {
            Filter = "StarTrail Studio project|*.stproj",
            Title = "StarTrail Studio"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public string? SelectProjectToSave(string projectName)
    {
        var dialog = new SaveFileDialog
        {
            Filter = "StarTrail Studio project|*.stproj",
            DefaultExt = ".stproj",
            AddExtension = true,
            FileName = projectName,
            Title = "StarTrail Studio"
        };
        return dialog.ShowDialog() == true ? dialog.FileName : null;
    }

    public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths)
    {
        ArgumentNullException.ThrowIfNull(includedPaths);
        if (includedPaths.Count == 0)
        {
            return null;
        }

        string firstName = Path.GetFileNameWithoutExtension(includedPaths[0]);
        string lastName = Path.GetFileNameWithoutExtension(includedPaths[^1]);
        string defaultName = SanitizeFileName($"StarTrailStudio_{firstName}_{lastName}_{includedPaths.Count}");
        string defaultDirectory = _lastExportDirectory ?? Path.GetDirectoryName(includedPaths[0]) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
        var dialog = new ExportDialog(defaultDirectory, defaultName, _lastExportFormat, _lastJpegQuality)
        {
            Owner = Application.Current.MainWindow
        };
        if (dialog.ShowDialog() != true || dialog.Result is null)
        {
            return null;
        }

        _lastExportDirectory = Path.GetDirectoryName(dialog.Result.FilePath);
        _lastExportFormat = dialog.Result.Format;
        _lastJpegQuality = dialog.Result.JpegQuality;
        return dialog.Result;
    }

    private static string SanitizeFileName(string value)
    {
        HashSet<char> invalidCharacters = Path.GetInvalidFileNameChars().ToHashSet();
        return string.Concat(value.Select(character => invalidCharacters.Contains(character) ? '_' : character));
    }

    public bool ConfirmNewProject()
    {
        var dialog = new NewProjectDialog
        {
            Owner = Application.Current.MainWindow
        };
        return dialog.ShowDialog() == true;
    }

    public UnsavedProjectChoice ConfirmUnsavedChanges() =>
        MessageBox.Show(Application.Current.MainWindow, Resource("UnsavedProjectPrompt"), "StarTrail Studio",
            MessageBoxButton.YesNoCancel, MessageBoxImage.Question) switch
        {
            MessageBoxResult.Yes => UnsavedProjectChoice.Save,
            MessageBoxResult.No => UnsavedProjectChoice.Discard,
            _ => UnsavedProjectChoice.Cancel
        };

    public bool ConfirmRecovery() => MessageBox.Show(Application.Current.MainWindow, Resource("RecoverProjectPrompt"),
        "StarTrail Studio", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;

    private static string Resource(string key) => Application.Current.FindResource(key).ToString()!;

    public void ShowError(string message) => MessageBox.Show(message, "StarTrail Studio", MessageBoxButton.OK, MessageBoxImage.Error);
}
