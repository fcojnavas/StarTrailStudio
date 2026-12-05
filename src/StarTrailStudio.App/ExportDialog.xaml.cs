using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.App;

public partial class ExportDialog : Window
{
    public ExportDialog(string defaultDirectory, string defaultFileName, ImageExportFormat format, int jpegQuality)
    {
        InitializeComponent();
        FolderTextBox.Text = defaultDirectory;
        FileNameTextBox.Text = defaultFileName;
        FormatComboBox.SelectedIndex = (int)format;
        QualitySlider.Value = Math.Clamp(jpegQuality, 10, 100);
        UpdateExportPreview();
    }

    public ExportOptions? Result { get; private set; }
    private ImageExportFormat SelectedFormat => (ImageExportFormat)Math.Max(0, FormatComboBox.SelectedIndex);
    private string SelectedExtension => SelectedFormat switch
    {
        ImageExportFormat.Png => ".png",
        ImageExportFormat.Tiff => ".tif",
        _ => ".jpg"
    };

    private void BrowseFolder(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = Application.Current.TryFindResource("ExportFolder") as string ?? "Export folder",
            InitialDirectory = Directory.Exists(FolderTextBox.Text) ? FolderTextBox.Text : null
        };
        if (dialog.ShowDialog(this) == true)
        {
            FolderTextBox.Text = dialog.FolderName;
        }
    }

    private void FormatChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!IsInitialized)
        {
            return;
        }

        JpegQualityPanel.IsEnabled = SelectedFormat == ImageExportFormat.Jpeg;
        JpegQualityPanel.Opacity = JpegQualityPanel.IsEnabled ? 1 : 0.5;
        UpdateExportPreview();
    }

    private void UpdatePreview(object sender, TextChangedEventArgs e)
    {
        if (IsInitialized)
        {
            UpdateExportPreview();
        }
    }

    private void UpdateExportPreview()
    {
        string name = NormalizeBaseName(FileNameTextBox.Text);
        PreviewTextBlock.Text = string.IsNullOrWhiteSpace(name) ? "—" : Path.Combine(FolderTextBox.Text, name + SelectedExtension);
    }

    private void AcceptExport(object sender, RoutedEventArgs e)
    {
        string directory = FolderTextBox.Text.Trim();
        string baseName = NormalizeBaseName(FileNameTextBox.Text);
        if (string.IsNullOrWhiteSpace(directory) || string.IsNullOrWhiteSpace(baseName))
        {
            ShowValidationMessage("Indica una carpeta y un nombre de archivo válidos.");
            return;
        }

        if (baseName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            ShowValidationMessage("El nombre contiene caracteres no permitidos.");
            return;
        }

        try
        {
            Directory.CreateDirectory(directory);
            string outputPath = Path.Combine(directory, baseName + SelectedExtension);
            if (File.Exists(outputPath) && MessageBox.Show("El archivo ya existe. ¿Quieres reemplazarlo?", "StarTrail Studio", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
            {
                return;
            }

            Result = new ExportOptions(outputPath, SelectedFormat, (int)QualitySlider.Value);
            DialogResult = true;
        }
        catch (Exception exception)
        {
            ShowValidationMessage(exception.Message);
        }
    }

    private void CancelExport(object sender, RoutedEventArgs e) => DialogResult = false;
    private static string NormalizeBaseName(string value)
    {
        string trimmed = value.Trim();
        string? extension = new[] { ".jpeg", ".jpg", ".png", ".tiff", ".tif" }.FirstOrDefault(extension => trimmed.EndsWith(extension, StringComparison.OrdinalIgnoreCase));
        if (extension is not null) { return trimmed[..^extension.Length]; }

        return trimmed;
    }

    private static void ShowValidationMessage(string message) => MessageBox.Show(message, "StarTrail Studio", MessageBoxButton.OK, MessageBoxImage.Warning);
}
