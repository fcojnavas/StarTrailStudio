using System.Diagnostics;
using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task CompareStackVersionResourcesAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 3, 1280, 720);
        var dialogs = new StackVersionDialogs(directory);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "cost-recovery.stproj")), new ThemeService(), new LanguageService());
        foreach (string path in codec.Paths) { model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 1280, PixelHeight = 720 })); }
        var clock = Stopwatch.StartNew();
        await RunVersionCommandAsync(model.StackCommand);
        double firstMs = clock.Elapsed.TotalMilliseconds;
        long oneVersion = model.CreateDocument().StackVersions.Sum(v => v.Pixels.LongLength * sizeof(float));
        clock.Restart();
        await RunVersionCommandAsync(model.StackCommand);
        double secondMs = clock.Elapsed.TotalMilliseconds;
        long twoVersions = model.CreateDocument().StackVersions.Sum(v => v.Pixels.LongLength * sizeof(float));
        Assert(oneVersion == 1280L * 720 * 3 * sizeof(float) && twoVersions == oneVersion * 2, "Retained RGB memory did not match the version count.");
        clock.Restart();
        await RunVersionCommandAsync(model.SaveProjectCommand);
        string report = $"Synthetic 3 x 1280x720 TIFF inputs; identical settings, two explicit completed stacks.\nFirst stack: {firstMs:F1} ms; retained linear RGB: {oneVersion} bytes.\nSecond stack: {secondMs:F1} ms; retained linear RGB: {twoVersions} bytes.\nSave two versions: {clock.Elapsed.TotalMilliseconds:F1} ms; project file: {new FileInfo(dialogs.Project).Length} bytes.\nRGB payload measurements exclude preview bitmaps, source decoding, metadata, optional reconstruction buffers and GC overhead; timings are illustrative and have no pass threshold.\n";
        await File.WriteAllTextAsync(Path.GetFullPath("artifacts/stack-versions/resources.txt"), report);
        Console.WriteLine(report);
    }
}
