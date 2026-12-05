using System.ComponentModel;
using System.IO;
using System.Text.RegularExpressions;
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
    private static IEnumerable<(string Name, Func<Task> Run)> StackingFlowUiCases() =>
        [("Stacking flow UI numbers detection and skips reused analysis", TestStackingFlowProgressAsync)];

    private static Task TestStackingFlowProgressAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-flow-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try { await CheckDefaultCleanupFlowAsync(directory, true); await CheckDefaultCleanupFlowAsync(directory, false); await CheckStackingFlowWindowAsync(directory); completion.SetResult(); }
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
    private static async Task CheckDefaultCleanupFlowAsync(string directory, bool spanish)
    {
        string work = Path.Combine(directory, spanish ? "default-cleanup-es" : "default-cleanup-en");
        Directory.CreateDirectory(work);
        var codec = new FlowCodec();
        var dialogs = new RegionalDialogs(work);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(work, "recovery.stproj")), new ThemeService(), new LanguageService());
        AddFlowImages(model, codec, work);
        (spanish ? model.SpanishCommand : model.EnglishCommand).Execute(null);
        model.RemoveNonStellarTrails = true;
        var evidence = new FlowEvidence(model);
        model.PropertyChanged += evidence.Changed;
        try
        {
            await RunVersionCommandAsync(model.StackCommand);
            Assert(dialogs.Error.Length == 0 && model.DisplayFrames.Any(f => f.IsFinalImage), "Default trail cleanup failed to finish stacking.");
            string label = spanish ? "Fase" : "Phase";
            string title = spanish ? "Detección de trazas" : "Trail detection";
            var detection = evidence.Statuses.Where(s => s.StartsWith(label + " 1/", StringComparison.Ordinal)).ToArray();
            Assert(detection.Length > 1 && detection.All(s => s.Contains(" · " + title, StringComparison.Ordinal)), "The detection phase must retain its name across actions.");
            Assert(detection.Any(s => s.Contains(spanish ? "Leyendo imagen" : "Reading image", StringComparison.Ordinal)), "The named phase must also display the current action.");
            Assert(evidence.Statuses[0].StartsWith(label + " 1/", StringComparison.Ordinal), "Default cleanup must start with numbered detection.");
            CheckFlowPhaseNumbers(evidence.Statuses, label, true);
        }
        finally { model.PropertyChanged -= evidence.Changed; }
    }
    private static async Task CheckStackingFlowWindowAsync(string directory)
    {
        string work = Path.Combine(directory, "stacking-flow");
        Directory.CreateDirectory(work);
        var codec = new FlowCodec();
        var dialogs = new RegionalDialogs(work);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(work, "recovery.stproj")), new ThemeService(), new LanguageService());
        AddFlowImages(model, codec, work);
        model.SpanishCommand.Execute(null);
        model.GroundMethod = GroundStackingMethod.RejectionMean;
        model.RemoveNonStellarTrails = true;
        var window = new StarTrailStudio.App.MainWindow { DataContext = model, Width = 1250, Height = 850 };
        Application.Current.MainWindow = window;
        window.Show();
        var evidence = new FlowEvidence(model);
        model.PropertyChanged += evidence.Changed;
        try
        {
            await RunVersionCommandAsync(model.StackCommand);
            AssertVersionChecks("Still progress did not distinguish preparation/statistics/combination.", dialogs.Error.Length == 0, evidence.Statuses.Any(s => s.Contains("Medir luminosidad", StringComparison.Ordinal)), evidence.Statuses.Any(s => s.Contains("Calcular promedio", StringComparison.Ordinal)), evidence.Statuses.Any(s => s.Contains("Combinar tomas", StringComparison.Ordinal)));
            Assert(evidence.Statuses[0].StartsWith("Fase 1/", StringComparison.Ordinal) && evidence.Statuses[0].Contains("Detección de trazas", StringComparison.Ordinal), "Automatic trail detection must be the first numbered phase.");
            CheckFlowPhaseNumbers(evidence.Statuses, "Fase", true);
            Assert(evidence.Previews > 0 && !evidence.PrematureComplete, "The stack did not preview or reported 100% before a final version existed.");
            int count = model.DisplayFrames.Count(f => f.IsFinalImage);
            model.GroundMethod = GroundStackingMethod.SingleFrame;
            model.SelectedFrame = model.Frames[1];
            evidence.Statuses.Clear();
            evidence.CancelOnPreview = true;
            await RunVersionCommandAsync(model.StackCommand);
            Assert(evidence.Cancelled && model.DisplayFrames.Count(f => f.IsFinalImage) == count, $"Cancelling a regional preview failed: cancelled={evidence.Cancelled}, versions={model.DisplayFrames.Count(f => f.IsFinalImage)}/{count}, previews={evidence.Previews}, statuses={string.Join(" | ", evidence.Statuses)}");
            Assert(evidence.Statuses.Any(s => s.StartsWith("Fase 1/", StringComparison.Ordinal) && s.Contains("Preparar", StringComparison.Ordinal)) && !evidence.Statuses.Any(s => s.Contains("Detección de trazas", StringComparison.Ordinal)), "Reused trail analysis must not reserve a detection phase.");
            CheckFlowPhaseNumbers(evidence.Statuses, "Fase", false);
            var stopped = model.PreviewImage;
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            Assert(ReferenceEquals(stopped, model.PreviewImage), "A late progress event replaced the cancelled preview.");
            evidence.CancelOnPreview = false;
            evidence.Statuses.Clear();
            model.EnglishCommand.Execute(null);
            await RunVersionCommandAsync(model.StackCommand);
            CheckFlowPhaseNumbers(evidence.Statuses, "Phase", true);
            Assert(evidence.Statuses.Any(s => s.Contains("Composition computed", StringComparison.Ordinal)), "Reused regional composition did not report completion in English.");
            evidence.Statuses.Clear();
            model.RemoveNonStellarTrails = false;
            await RunVersionCommandAsync(model.StackCommand);
            CheckFlowPhaseNumbers(evidence.Statuses, "Phase", true);
            Assert(!evidence.Statuses.Any(s => s.Contains("Trail detection", StringComparison.Ordinal)), "Disabled cleanup must not add trail detection.");
        }
        finally { model.PropertyChanged -= evidence.Changed; model.SpanishCommand.Execute(null); window.Close(); }
    }

    private static void CheckFlowPhaseNumbers(List<string> statuses, string label, bool completed)
    {
        var pattern = new Regex("^" + label + @" (\d+)/(\d+)", RegexOptions.CultureInvariant, TimeSpan.FromSeconds(1));
        var numbered = statuses.Select(s => pattern.Match(s)).Where(m => m.Success).ToArray();
        Assert(numbered.Length > 0, "No numbered status was published.");
        int total = int.Parse(numbered[0].Groups[2].Value, System.Globalization.CultureInfo.InvariantCulture);
        var phases = numbered.Select(m => int.Parse(m.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
        Assert(numbered.All(m => m.Groups[2].Value == numbered[0].Groups[2].Value) && phases[0] == 1 && phases.SequenceEqual(phases.Order()), "The phase total changes, skips detection or moves backwards.");
        if (completed) { Assert(phases[^1] == total, "The operation does not reach its last numbered phase."); }
    }
    private sealed class FlowEvidence(MainWindowViewModel model)
    {
        public List<string> Statuses { get; } = [];
        public int Previews { get; private set; }
        public bool PrematureComplete { get; private set; }
        public bool CancelOnPreview { get; set; }
        public bool Cancelled { get; private set; }
        private bool IsPremature(PropertyChangedEventArgs e) => e.PropertyName == nameof(model.ProgressValue) && model.IsBusy && model.ProgressValue >= 100 && !model.DisplayFrames.Any(f => f.IsFinalImage);
        public void Changed(object? sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(model.StatusText)) { Statuses.Add(model.StatusText); }
            if (IsPremature(e)) { PrematureComplete = true; }
            if (e.PropertyName != nameof(model.PreviewImage) || !model.IsBusy || model.CanBrowse) { return; }
            Previews++;
            if (CancelOnPreview) { Cancelled = true; model.CancelCommand.Execute(null); }
        }
    }

    private static void AddFlowImages(MainWindowViewModel model, IImageCodec codec, string directory)
    {
        for (int i = 0; i < 5; i++)
        {
            var image = new LinearImage(160, 100);
            Array.Fill(image.Data, .02f + i * .001f);
            for (int c = 0; c < 3; c++) { image.Data[(20 * 160 + 20 + i * 12) * 3 + c] = .8f; }
            string path = Path.Combine(directory, $"flow-{i:00}.tiff");
            codec.EncodeLinear(image, path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, IsIncluded = true, PixelWidth = image.Width, PixelHeight = image.Height }));
        }
        model.SelectedFrame = model.Frames[0];
        model.Sky.Polygon = [new(0, 0), new(1, 0), new(1, .6), new(0, .6)];
        model.Sky.Feather = 0;
    }

    private sealed class FlowCodec : IImageCodec
    {
        private readonly WpfImageCodec _codec = new();
        public ImageMetadata ReadMetadata(string path) => _codec.ReadMetadata(path);
        public PixelBuffer Decode(string path, int? maxDimension = null) { Thread.Sleep(25); return _codec.Decode(path, maxDimension); }
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => _codec.DecodePreview(path, maximum);
        public LinearImage DecodeLinear(string path, int? maximum = null) { Thread.Sleep(35); return _codec.DecodeLinear(path, maximum); }
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => _codec.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => _codec.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90) => _codec.EncodeLinear(image, path, quality);
    }
}




