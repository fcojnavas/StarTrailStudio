using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task CheckRegionalSingleInputExportAsync(string directory)
    {
        string work = Path.Combine(directory, "single-input");
        Directory.CreateDirectory(work);
        var codec = new WpfImageCodec();
        var dialogs = new RegionalDialogs(work);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(work, "recovery.stproj")), new ThemeService(), new LanguageService());
        AddRegionalFixture(model, codec, work);
        for (int i = 0; i < model.Frames.Count; i++) { model.Frames[i].IsIncluded = i == 0; }
        model.Sky.Polygon = [new(0, 0), new(1d / 3, 0), new(1d / 3, 1), new(0, 1)];
        model.Sky.Feather = 0;
        model.SkyMethod = GroundStackingMethod.SingleFrame;
        model.GroundMethod = GroundStackingMethod.Lighten;
        model.SelectedFrame = model.Frames[^1];
        await RunVersionCommandAsync(model.ExportCommand);
        AssertVersionChecks("Direct single-input regional export failed: " + dialogs.Error, dialogs.Error.Length == 0, File.Exists(dialogs.Output));
        var expected = codec.DecodeLinear(model.Frames[^1].FilePath);
        var ground = codec.DecodeLinear(model.Frames[0].FilePath);
        Array.Copy(ground.Data, 3, expected.Data, 3, 6);
        CheckLinearTrailsSamples(codec.DecodeLinear(dialogs.Output), expected, "Direct export uses the excluded photo only for the reference region");
        model.IsTimelapse = true;
        await RunVersionCommandAsync(model.ExportCommand);
        CheckLinearTrailsSamples(codec.DecodeLinear(dialogs.Output), ground, "Single-input Timelapse does not inherit Trails regional choices");
    }
}
