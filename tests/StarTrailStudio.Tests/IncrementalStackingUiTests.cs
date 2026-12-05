using System.IO;
using System.Text.Json;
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
    private static Task RunIncrementalStackingUiAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
            LoadTestResources(app);
            string directory = Path.GetFullPath("artifacts/intermediate-stack-review/ui");
            Directory.CreateDirectory(directory);
            try
            {
                var window = CreateIncrementalReviewWindow(directory);
                File.WriteAllText(Path.Combine(directory, "ready.txt"), Environment.ProcessId.ToString(System.Globalization.CultureInfo.InvariantCulture));
                app.Run(window);
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static StarTrailStudio.App.MainWindow CreateIncrementalReviewWindow(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 6, 640, 360);
        var model = new MainWindowViewModel(codec, new ReviewVersionDialogs(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        foreach (string path in codec.Paths) { model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 640, PixelHeight = 360 })); }
        model.Sky.Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)];
        model.Sky.Feather = .01;
        model.GroundMethod = GroundStackingMethod.Darken;
        model.Advanced.Improved = true;
        model.SelectedFrame = model.Frames[0];
        var stages = new List<string>();
        int recorded = 0;
        model.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(model.StatusText) && model.IsBusy) { stages.Add(model.StatusText); }
            if (e.PropertyName != nameof(model.IsBusy) || model.IsBusy) { return; }
            var versions = model.CreateDocument().StackVersions;
            if (versions.Count <= recorded) { return; }
            var version = versions[^1];
            var originals = codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray();
            var expected = LinearStacker.Stack(originals.Length, i => originals[i], SkyMaskRasterizer.Rasterize(model.Sky, 640, 360), new LinearStackingOptions(model.Advanced.Improved, model.GroundMethod, model.SkyMethod));
            RegionalStackingTests.Near(new LinearImage(version.Width, version.Height, version.Pixels), expected, "UI restack");
            File.WriteAllText(Path.Combine(directory, "stack-" + versions.Count + ".json"), JsonSerializer.Serialize(new { Versions = versions.Count, codec.LinearReads, Sky = model.SkyMethod, Ground = model.GroundMethod, Status = model.StatusText, Stages = stages, Numerics = "passed" }, new JsonSerializerOptions { WriteIndented = true }));
            recorded = versions.Count;
            stages.Clear();
        };
        return new StarTrailStudio.App.MainWindow { DataContext = model, Title = "Incremental stacking review", Width = 1400, Height = 900 };
    }
}
