using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static IEnumerable<(string Name, Func<Task> Run)> DevelopMaskBatchCases() =>
        [("Develop mask batches report progress and preserve masks on cancellation or failure", TestDevelopMaskBatchesAsync)];

    private static Task TestDevelopMaskBatchesAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-mask-batch-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try
                {
                    foreach (string outcome in new[] { "success", "cancel", "failure" }) { await CheckDevelopMaskBatchAsync(directory, outcome); }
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

    private static async Task CheckDevelopMaskBatchAsync(string directory, string outcome)
    {
        var codec = new WpfImageCodec();
        var paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, i + ".tiff")).ToArray();
        for (int i = 0; i < paths.Length; i++) { codec.EncodeLinear(SelectionLandscape(1, true, .4 + i * .15), paths[i]); }
        using var gated = new DevelopMaskGateCodec(codec, paths[1]) { Fail = outcome == "failure" };
        var dialogs = new StackPreviewDialogs();
        var model = new MainWindowViewModel(gated, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        foreach (string path in paths)
        {
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 320, PixelHeight = 200,
                DevelopMask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] } }));
        }
        bool english = outcome == "cancel";
        Application.Current.Resources.MergedDictionaries[2] = new ResourceDictionary { Source = ThemeUri(english ? "Light" : "Dark") };
        (english ? model.EnglishCommand : model.SpanishCommand).Execute(null);
        model.SelectedFrame = model.Frames[0];
        model.SelectDevelopTarget(DevelopTarget.Ground);
        await model.BeginDevelopSelectionAsync();
        string before = JsonSerializer.Serialize(model.Frames.Select(f => f.Model.DevelopMask));
        model.ApplyDevelopMaskToAll = model.DetectDevelopMaskPerPhoto = true;
        var window = new StarTrailStudio.App.MainWindow { DataContext = model, Width = 1250, Height = 850 };
        window.Show();
        var list = (ListBox)window.FindName("FrameList");
        window.UpdateLayout();
        var idleBackground = FrameListBackground(list);
        var operation = model.AcceptDevelopSelectionAsync();
        try
        {
            await gated.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            VerifyDevelopMaskBatchProgress(model, before, english);
            window.UpdateLayout();
            Assert(!list.IsEnabled && list.Items.Count == paths.Length, "Busy frame list changed its items or allowed browsing.");
            Assert(FrameListBackground(list).SequenceEqual(idleBackground), "Busy frame list replaced its themed background and hid the photo rows.");
            await model.AcceptDevelopSelectionAsync();
            await Dispatcher.Yield(DispatcherPriority.Background);
            Assert(gated.Reads == 1, "Repeated approval started another batch.");
            if (outcome == "cancel") { model.CancelCommand.Execute(null); }
            gated.Release.Set();
            await operation.WaitAsync(TimeSpan.FromSeconds(5));
            Assert(list.IsEnabled && list.Items.Count == paths.Length, "Frame list did not restore browsing after the batch.");
            VerifyDevelopMaskBatchResult(model, dialogs, codec, paths, outcome, before);
        }
        finally
        {
            gated.Release.Set();
            await operation;
            window.Close();
            model.SelectedFrame = null;
            WaitDevelopPreview(model);
        }
    }

    private static byte[] FrameListBackground(ListBox list)
    {
        var image = new RenderTargetBitmap((int)Math.Ceiling(list.ActualWidth), (int)Math.Ceiling(list.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        image.Render(list);
        var pixel = new byte[4];
        image.CopyPixels(new Int32Rect(image.PixelWidth / 2, image.PixelHeight - 10, 1, 1), pixel, 4, 0);
        return pixel;
    }

    private static void VerifyDevelopMaskBatchProgress(MainWindowViewModel model, string before, bool english)
    {
        Assert(model.IsBusy && !model.CanBrowse && !model.CanEdit && model.CancelCommand.CanExecute(null), "Batch preparation did not expose a cancellable busy state.");
        Assert(model.ProgressValue > 0 && model.ProgressValue < 100 && model.StatusText.Contains("2/3", StringComparison.Ordinal), "Batch preparation did not report determinate photo progress.");
        Assert(model.StatusText.Contains(english ? "Detecting masks" : "Detectando máscaras", StringComparison.Ordinal), "Batch progress is not localized.");
        Assert(before == JsonSerializer.Serialize(model.Frames.Select(f => f.Model.DevelopMask)), "Batch preparation committed masks before all detections completed.");
    }

    private static void VerifyDevelopMaskBatchResult(MainWindowViewModel model, StackPreviewDialogs dialogs, WpfImageCodec codec, string[] paths, string outcome, string before)
    {
        Assert(!model.IsBusy && model.CanEdit && !model.CancelCommand.CanExecute(null), "Batch preparation did not restore command state.");
        if (outcome == "success")
        {
            Assert(Numeric.NearlyEqual(model.ProgressValue, 100) && model.EditingDevelopMask is null && dialogs.Error.Length == 0, "Successful approval did not finish normally.");
            for (int i = 1; i < paths.Length; i++)
            {
                var expected = AutomaticSkyMask.Detect(codec.DecodeLinear(paths[i], 1600));
                Assert(JsonSerializer.Serialize(model.Frames[i].Model.DevelopMask) == JsonSerializer.Serialize(expected), "Batch detection changed a photo's expected mask.");
            }
            return;
        }
        Assert(model.EditingDevelopMask is not null && before == JsonSerializer.Serialize(model.Frames.Select(f => f.Model.DevelopMask)), "Canceled or failed approval changed saved masks or lost the draft.");
        Assert((dialogs.Error.Length > 0) == (outcome == "failure"), "Cancellation displayed an error or a failed detection was hidden.");
    }

    private sealed class DevelopMaskGateCodec(IImageCodec inner, string gatedPath) : IImageCodec, IDisposable
    {
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public ManualResetEventSlim Release { get; } = new();
        public bool Fail { get; init; }
        public int Reads { get; private set; }
        public LinearImage DecodeLinear(string path, int? maximum = null)
        {
            if (path == gatedPath)
            {
                Reads++;
                Started.TrySetResult();
                if (!Release.Wait(TimeSpan.FromSeconds(10))) { throw new TimeoutException("Batch test read timed out."); }
                if (Fail) { throw new IOException("Simulated mask read failure."); }
            }
            return inner.DecodeLinear(path, maximum);
        }
        public ImageMetadata ReadMetadata(string path) => inner.ReadMetadata(path);
        public PixelBuffer Decode(string path, int? maxDimension = null) => inner.Decode(path, maxDimension);
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => inner.DecodePreview(path, maximum);
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => inner.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => inner.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90) => inner.EncodeLinear(image, path, quality);
        public void Dispose() => Release.Dispose();
    }
}
