using System.Reflection;
using System.IO;
using System.Windows;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static IEnumerable<(string Name, Func<Task> Run)> StackStatusCases() =>
        [("Stack status distinguishes list numbers, pass counts and reference-only endpoints", TestStackStatusAsync)];

    private static Task TestStackStatusAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-status-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            try
            {
                LoadTestResources(app);
                new LanguageService().Apply("en");
                CheckStackStatus(directory);
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
            finally { app.Shutdown(); Directory.Delete(directory, true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S3011", Justification = "Test presentation and frame selection without exposing private view-model methods as public API.")]
    private static void CheckStackStatus(string directory)
    {
        var model = new MainWindowViewModel(new WpfImageCodec(), new StackPreviewDialogs(), new ProjectSessionService(), new ThemeService(), new LanguageService());
        model.RemoveNonStellarTrails = true;
        for (int i = 1; i <= 100; i++)
        {
            string path = Path.Combine(directory, $"frame-{i:D3}.jpg");
            File.WriteAllBytes(path, []);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 320, PixelHeight = 200 }));
        }
        var select = typeof(MainWindowViewModel).GetMethod("SelectStillFrames", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var format = typeof(MainWindowViewModel).GetMethod("StillProgressText", BindingFlags.Instance | BindingFlags.NonPublic)!;
        var paths = model.Frames.Select(frame => frame.FilePath).ToArray();
        object?[] args = [paths, new TimelapseSettings { Mode = TimelapseMode.Accumulative }, null];
        select.Invoke(model, args);
        var indices = (int[])args[2]!;
        Assert(indices.Length == 98 && indices[0] == 1 && indices[^1] == 98, "Reference-only endpoints did not explain the 100-to-98 frame count.");
        var details = new StillStackProgressInfo(StillStackWork.Stacking, new(LinearStackingPhase.Measuring, 1, 3), 40, 1, 1, 3, 6);
        var update = new StackProgress(83, 98, paths[83], null, Details: details);
        string text = (string)format.Invoke(model, [update])!;
        Assert(text.Contains("Frame 84/100", StringComparison.Ordinal) && text.Contains("Stacking 83/98", StringComparison.Ordinal), "Status confused the imported frame number with progress through included frames.");
        Assert(text.Contains("First and last photos", StringComparison.Ordinal), "Status did not explain reference-only endpoints.");
        CheckSkyNoiseStatus(model, format, update with { Details = details with { ReducingSkyNoise = true } });
        model.UseEndpointsAsReferences = false;
        select.Invoke(model, args);
        Assert(((int[])args[2]!).Length == 100, "Disabling reference-only endpoints did not restore all frames.");
        text = (string)format.Invoke(model, [update with { Completed = 84, Total = 100 }])!;
        Assert(!text.Contains("First and last photos", StringComparison.Ordinal), "Status reported references when the option is disabled.");
        text = (string)format.Invoke(model, [update with { CurrentPath = paths[17] }])!;
        Assert(text.Contains("Frame 18/100", StringComparison.Ordinal) && text.Contains("Stacking 83/98", StringComparison.Ordinal), "Reverse ordering changed the frame's list identity.");
        text = (string)format.Invoke(model, [update with { Details = details with { Work = StillStackWork.Preparing } }])!;
        Assert(text.Contains("Preparation 83/98", StringComparison.Ordinal), "Preparation was labeled as stacking.");
        model.Frames[40].IsIncluded = false;
        text = (string)format.Invoke(model, [update with { Completed = 82, Total = 99, Details = null }])!;
        Assert(text.Contains("Frame 84/100", StringComparison.Ordinal) && text.Contains("82/99", StringComparison.Ordinal), "Unchecked frames renumbered the original list in classic progress.");
    }

    private static void CheckSkyNoiseStatus(MainWindowViewModel model, MethodInfo format, StackProgress reducing)
    {
        string text = (string)format.Invoke(model, [reducing])!;
        Assert(text.Contains("Reducing sky noise") && text.Contains("neighboring frames") && text.Contains("Frame 84/100") && text.Contains("Stacking 83/98"), "Noise reduction did not explain its work while retaining the target frame and pass progress.");
        model.SpanishCommand.Execute(null);
        text = (string)format.Invoke(model, [reducing])!;
        Assert(text.Contains("Reducir ruido del cielo") && text.Contains("tomas vecinas") && text.Contains("Medir luminosidad"), "The noise-reduction operation did not localize or retain the stacking stage.");
        model.EnglishCommand.Execute(null);
    }
}
