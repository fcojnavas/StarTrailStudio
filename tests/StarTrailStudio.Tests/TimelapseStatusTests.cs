using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static IEnumerable<(string Name, Func<Task> Run)> TimelapseStatusCases() =>
        [("Timelapse status numbers active phases and localizes preview and export progress", TestTimelapseStatusAsync)];

    private static Task TestTimelapseStatusAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            app.Startup += async (_, _) =>
            {
                try { await CheckTimelapseStatusAsync(); completion.SetResult(); }
                catch (Exception ex) { completion.SetException(ex); }
                finally { app.Shutdown(); }
            };
            app.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static async Task CheckTimelapseStatusAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "timelapse-status-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        var codec = new TimelapseStatusCodec();
        var dialogs = new TimelapseStatusDialogs(directory);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        AddFlowImages(model, codec, directory);
        model.IsTimelapse = true;
        model.RemoveNonStellarTrails = false;
        model.UseEndpointsAsReferences = false;
        model.Frames[1].IsIncluded = false;
        model.Timelapse.Mode = TimelapseMode.Accumulative;
        model.Timelapse.Height = 0;
        model.Timelapse.Reverse = true;
        model.Timelapse.GrowthSeconds = 6d / model.Timelapse.Fps;
        model.Timelapse.Deflicker = true;
        var window = new StarTrailStudio.App.MainWindow { DataContext = model, Width = 1250, Height = 850 };
        Application.Current.MainWindow = window;
        window.Show();
        try
        {
            model.SpanishCommand.Execute(null);
            await CheckTimelapseRunAsync(model, codec, "preview", "es", 4);
            Assert(model.CanPlayVideo, "Preview did not complete.");
            model.EnglishCommand.Execute(null);
            model.Timelapse.Deflicker = false;
            await CheckTimelapseRunAsync(model, codec, "png", "en", 3);
            model.SpanishCommand.Execute(null);
            model.Frames[1].IsIncluded = true;
            model.RemoveNonStellarTrails = true;
            await CheckTimelapseRunAsync(model, codec, "preview", "es", 4);
            await CheckTimelapseRunAsync(model, codec, "preview", "es", 3);
            Assert(dialogs.Error.Length == 0, "Timelapse failed: " + dialogs.Error);
        }
        finally
        {
            model.ClearVideoPreview();
            window.Close();
            Directory.Delete(directory, true);
        }
    }

    private static async Task CheckTimelapseRunAsync(MainWindowViewModel model, TimelapseStatusCodec codec, string kind, string language, int phases)
    {
        var statuses = new List<string>();
        var values = new List<double>();
        void Changed(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(model.StatusText)) { statuses.Add(model.StatusText); }
            if (e.PropertyName == nameof(model.ProgressValue)) { values.Add(model.ProgressValue); }
        }
        SetTimelapseStatusGate(model, codec, kind);
        model.PropertyChanged += Changed;
        try { await model.GenerateVideoAsync(kind); }
        finally { model.PropertyChanged -= Changed; }
        await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
        CheckTimelapseEvidence(model, language, phases, statuses, values);
    }

    private static void SetTimelapseStatusGate(MainWindowViewModel model, TimelapseStatusCodec codec, string kind)
    {
        string? gate = Environment.GetEnvironmentVariable("STARTRAIL_TIMELAPSE_UI_GATE");
        if (gate is null) { return; }
        if (kind == "preview" && model.Timelapse.Deflicker) { codec.Gate = gate + "-preview"; }
        if (kind == "png") { codec.Gate = gate + "-sequence"; }
    }

    private static void CheckTimelapseEvidence(MainWindowViewModel model, string language, int phases, List<string> statuses, List<double> values)
    {
        string label = language == "es" ? "Fase" : "Phase";
        string work = language == "es" ? "Generar previsualización" : "Render and save sequence";
        CheckFlowPhaseNumbers(statuses, label, true);
        Assert(statuses.Where(s => s.StartsWith(label + " ", StringComparison.Ordinal)).All(s => s.Contains($"/{phases} · ", StringComparison.Ordinal)), "Timelapse phase total includes disabled or reused work.");
        Assert(values.SequenceEqual(values.Order()) && Math.Abs(model.ProgressValue - 100) < .0001, "Timelapse progress moved backwards or failed to complete.");
        Assert(statuses.Any(s => s.Contains(work, StringComparison.Ordinal) && s.Contains("6/6", StringComparison.Ordinal)), "Status lost the generated output count.");
        Assert(statuses.Any(s => s.Contains(language == "es" ? "Fotograma 5/5" : "Frame 5/5", StringComparison.Ordinal) && s.Contains("flow-04.tiff", StringComparison.Ordinal)), "Reverse selection lost the source's original list position.");
        Assert(model.StatusText == statuses[^1] && !model.StatusText.StartsWith(label + " ", StringComparison.Ordinal), "Late progress replaced the completion message.");
    }

    private sealed class TimelapseStatusCodec : IImageCodec
    {
        private readonly WpfImageCodec _inner = new();
        public string? Gate { get; set; }
        public ImageMetadata ReadMetadata(string path) => _inner.ReadMetadata(path);
        public PixelBuffer Decode(string path, int? maxDimension = null) => _inner.Decode(path, maxDimension);
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => _inner.DecodePreview(path, maximum);
        public LinearImage DecodeLinear(string path, int? maximum = null) => _inner.DecodeLinear(path, maximum);
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => _inner.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => _inner.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90)
        {
            if (Gate is { } gate)
            {
                Gate = null;
                File.WriteAllText(gate + ".ready", path);
                var timeout = DateTime.UtcNow.AddMinutes(3);
                while (!File.Exists(gate + ".release"))
                {
                    if (DateTime.UtcNow > timeout) { throw new TimeoutException("WinApp verification was not released."); }
                    Thread.Sleep(50);
                }
            }
            _inner.EncodeLinear(image, path, quality);
        }
    }

    private sealed class TimelapseStatusDialogs(string directory) : IDialogService
    {
        public string Error { get; private set; } = "";
        public string[] SelectImages() => [];
        public string? SelectFolder() => directory;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => null;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => null;
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => Error = message;
    }
}
