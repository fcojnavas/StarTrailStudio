using System.IO;
using System.Windows;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task TestOptionalStarDetectionAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-optional-stars-" + Guid.NewGuid().ToString("N"));
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                Directory.CreateDirectory(directory);
                VerifyOptionalStars(directory);
                app.Shutdown();
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
            finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void VerifyOptionalStars(string directory)
    {
        var codec = new WpfImageCodec();
        var paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
        var model = new MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        for (int i = 0; i < paths.Length; i++)
        {
            codec.Encode(StarRemovalFixture(i), paths[i]);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = paths[i], PixelWidth = 128, PixelHeight = 128 }));
        }
        model.RemoveNonStellarTrails = true;
        model.IsBusy = true;
        var preparation = model.PrepareCorrectionsAsync(paths, CancellationToken.None);
        PumpSelectionTask(preparation);
        var disabled = preparation.GetAwaiter().GetResult()!;
        Assert(disabled.All(f => !f.StarsAnalyzed && f.StarAnalysisVersion == 0 && f.Trails.All(t => t.Kind != TrailKind.Star)), "Deselected stars were detected or marked analyzed.");
        Assert(model.Frames.All(f => f.Model.Trails.All(t => t.Kind != TrailKind.Star)), "Deselected stars were stored in the project.");
        var coordinator = new StackingCoordinator(codec);
        var stacking = coordinator.StackAsync(paths, 128, null, CancellationToken.None, corrections: disabled);
        PumpSelectionTask(stacking);
        var uncleaned = stacking.GetAwaiter().GetResult();
        Assert(uncleaned.Pixels[(20 * 128 + 20) * 4] == StarRemovalFixture(2).Pixels[(20 * 128 + 20) * 4], "Deselected stars changed during stacking.");
        model.IsBusy = false;
        model.StarSelection = true;
        model.IsBusy = true;
        preparation = model.PrepareCorrectionsAsync(paths, CancellationToken.None);
        PumpSelectionTask(preparation);
        var enabled = preparation.GetAwaiter().GetResult()!;
        Assert(enabled.All(f => f.StarsAnalyzed && f.StarAnalysisVersion == TemporalTrailCleaner.StellarRemovalVersion), "Enabling stars did not refresh the analysis state.");
        Assert(enabled[2].Trails.Count(t => t.Kind == TrailKind.Star && t.IsEnabled) == 2, "Enabling stars did not detect the known stellar sources.");
        stacking = coordinator.StackAsync(paths, 128, null, CancellationToken.None, corrections: enabled);
        PumpSelectionTask(stacking);
        Assert(stacking.GetAwaiter().GetResult().Pixels[(20 * 128 + 20) * 4] == 20, "Selected stars were not removed from the stack.");
        model.IsBusy = false;
        model.SelectedFrame = null;
    }
}