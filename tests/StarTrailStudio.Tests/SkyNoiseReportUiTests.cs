using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunSkyNoiseReportUiTestsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-noise-report-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try
                {
                    await CheckSkyNoiseReportWindowAsync(directory, false);
                    await CheckSkyNoiseReportWindowAsync(directory, true);
                    completion.SetResult();
                }
                catch (Exception ex) { completion.SetException(ex); }
                finally { app.Shutdown(); }
            };
            try { app.Run(); }
            finally { Directory.Delete(directory, true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static async Task CheckSkyNoiseReportWindowAsync(string directory, bool mixed)
    {
        var codec = new WpfImageCodec();
        var dialogs = new StackPreviewDialogs();
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        model.SpanishCommand.Execute(null);
        AddSkyNoiseTestFrames(model, codec, directory, mixed);
        model.Sky.Polygon = SkyNoiseTests.Mask().Polygon;
        model.Sky.Feather = 0;
        model.Advanced.SkyNoise.Enabled = true;
        model.Advanced.Improved = !mixed;
        model.ReverseOrder = mixed;
        model.RemoveNonStellarTrails = false;
        model.AlignFrames = false;
        var window = new MainWindow { DataContext = model, Width = 1400, Height = 900 };
        var statuses = new List<string>();
        model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(model.StatusText)) { statuses.Add(model.StatusText); } };
        Application.Current.MainWindow = window;
        try
        {
            window.Show();
            Assert(!model.HasSkyNoiseReport, "An unprocessed project displayed a sky-noise result.");
            await RunVersionCommandAsync(model.StackCommand);
            Assert(dialogs.Error.Length == 0, "Sky noise reporting failed: " + dialogs.Error);
            VerifySkyNoiseReport(window, model, mixed);
            Assert(statuses.Any(status => status.Contains("Reducir ruido del cielo (alinear y combinar tomas vecinas)")), "The live stacking status did not identify sky noise reduction.");
            string skipped = mixed ? "1" : "0";
            model.EnglishCommand.Execute(null);
            window.UpdateLayout();
            Assert(model.SkyNoiseReportText.Contains("Last stack") && model.SkyNoiseReportText.Contains("Untreated: " + skipped), "The sky-noise report did not localize to English.");
            model.Advanced.SkyNoise.Enabled = false;
            model.StudioChanged("Advanced.SkyNoise.Enabled");
            await RunVersionCommandAsync(model.StackCommand);
            Assert(!model.HasSkyNoiseReport && !model.StatusText.Contains("skipped"), "A stack without sky noise reduction reused an old warning.");
        }
        finally { window.Close(); }
    }

    private static void AddSkyNoiseTestFrames(MainWindowViewModel model, WpfImageCodec codec, string directory, bool mixed)
    {
        for (int i = 0; i < 5; i++)
        {
            var image = mixed && i % 2 != 0 ? new LinearImage(256, 192) : SkyNoiseTests.Scene(i, true, trail: 8);
            string path = Path.Combine(directory, $"noise-{mixed}-{i}.tiff");
            codec.EncodeLinear(image, path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 256, PixelHeight = 192, IsIncluded = !mixed || i != 1 }));
        }
    }

    private static void VerifySkyNoiseReport(MainWindow window, MainWindowViewModel model, bool mixed)
    {
        window.UpdateLayout();
        var section = Descendants(window).OfType<Expander>().Single(e => e.Tag?.ToString() == "sky-noise");
        section.IsExpanded = true;
        window.UpdateLayout();
        var report = Descendants(window).OfType<TextBlock>().Single(t => AutomationProperties.GetAutomationId(t) == "SkyNoiseReductionReport");
        string count = mixed ? "3/4" : "5/5";
        string skipped = mixed ? "1" : "0";
        Assert(model.HasSkyNoiseReport && report.IsVisible, "The sky-noise report is not visible.");
        Assert(report.Text.Contains(count) && report.Text.Contains("Sin tratar: " + skipped), "The visible sky-noise report miscounted processed photos or stacking passes.");
        Assert(report.Text.Contains("Cobertura del cielo:"), "The visible sky-noise report omitted its coverage.");
        if (mixed)
        {
            Assert(model.StatusText.Contains("omitida en 1/4"), "Stack completion did not warn about untreated photos.");
            Assert(report.ToolTip.ToString()!.Contains("noise-True-3.tiff") && !report.ToolTip.ToString()!.Contains("noise-True-1.tiff"), "Skipped filenames ignored reverse order or excluded photos.");
        }
    }
}
