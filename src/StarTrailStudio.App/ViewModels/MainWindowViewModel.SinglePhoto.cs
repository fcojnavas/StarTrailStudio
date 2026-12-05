using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private async Task ExportSinglePhotoAsync(string path, ExportOptions options)
    {
        using var cancellation = new CancellationTokenSource();
        _operationCancellation = cancellation;
        IsBusy = true;
        ProgressValue = 0;
        StatusText = GetResourceText("ProcessingSinglePhoto", "Processing photograph…");
        try
        {
            var document = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(CreateDocument()))!;
            if (IsTimelapse) { document.Advanced.LightPollution = document.Timelapse.Processing.LightPollution; }
            await Task.Run(() =>
            {
                var image = ProcessSinglePhoto(document, path, cancellation.Token);
                cancellation.Token.ThrowIfCancellationRequested();
                _codec.EncodeLinear(image, options.FilePath, options.JpegQuality);
            }, cancellation.Token);
            ProgressValue = 100;
            StatusText = string.Format(System.Globalization.CultureInfo.CurrentCulture, GetResourceText("ExportCompleted", "Exported: {0}"), Path.GetFileName(options.FilePath));
        }
        catch (OperationCanceledException) { StatusText = GetResourceText("Cancelled", "Operation cancelled"); }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
            StatusText = GetResourceText("ExportFailed", "Could not export the image.");
        }
        finally
        {
            _operationCancellation = null;
            IsBusy = false;
        }
    }

    private LinearImage ProcessSinglePhoto(ProjectDocument document, string path, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        var frame = document.Frames.First(f => f.FilePath == path);
        var mask = frame.DevelopMask ?? document.Sky;
        var image = RegionalDevelop.Apply(_codec.DecodeLinear(path), frame.Development, mask, token);
        var pollution = (IsTimelapse ? frame.TimelapseLightPollution : frame.LightPollution) ?? document.Advanced.LightPollution;
        if (pollution.Enabled)
        {
            var reference = RegionalDevelop.Apply(_codec.DecodeLinear(path, 1200), frame.Development, mask, token);
            new LightPollutionCorrection(reference, pollution, token).Apply(image, token);
        }
        return image;
    }
}
