using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task TestStackPreviewViewportAsync()
    {
        LinearStackProgressTests.Run();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                Directory.CreateDirectory(directory);
                var codec = new WpfImageCodec();
                var pixels = new PixelBuffer(3000, 1800, new byte[3000 * 1800 * 4]);
                string[] paths = [Path.Combine(directory, "first.png"), Path.Combine(directory, "second.png"), Path.Combine(directory, "third.png")];
                foreach (string path in paths) { codec.Encode(pixels, path); }
                TestStackPreviewFit(codec, paths, directory, false);
                TestStackPreviewFit(codec, paths, directory, true);
                app.Shutdown();
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
            finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }
    private static void TestStackPreviewFit(WpfImageCodec codec, string[] paths, string directory, bool developed)
    {
        var dialogs = new StackPreviewDialogs();
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        foreach (string path in paths)
        {
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 3000, PixelHeight = 1800 }));
        }
        if (developed) { model.Develop.Exposure = .25; }
        var viewer = new ImageViewport();
        var image = (Image)((ScrollViewer)viewer.Children[0]).Content;
        int previews = 0;
        int partialPreviews = 0;
        string? failure = null;
        model.PropertyChanged += (_, change) => UpdateStackPreview(model, change, viewer, image, ref previews, ref partialPreviews, ref failure);
        model.StackCommand.Execute(null);
        WaitForStackPreview(model);
        Assert(!model.IsBusy && model.DisplayFrames.Any(f => f.IsFinalImage && f.Model.PixelWidth == 3000), $"Stack did not complete with the native result: {dialogs.Error}, native {model.PreviewPixelWidth}, developed {developed}.");
        Assert(previews > 0 && partialPreviews > 0, "Stack did not publish a partial reduced preview before completion.");
        Assert(failure is null, failure ?? "");
        partialPreviews = 0;
        model.StackCommand.Execute(null);
        WaitForStackPreview(model);
        Assert(partialPreviews > 0 && dialogs.Error.Length == 0, "Explicit repeat stacking bypassed progress through the cache.");
        double expectedZoom = Math.Min(100, 2500 * System.Windows.Media.VisualTreeHelper.GetDpi(viewer).DpiScaleX / 3000 * 100);
        Assert(Math.Abs(viewer.ZoomPercentage - expectedZoom) < .01, "Fit zoom must remain relative to the native result.");
    }

    private static void UpdateStackPreview(MainWindowViewModel model, System.ComponentModel.PropertyChangedEventArgs change, ImageViewport viewer, Image image, ref int previews, ref int partialPreviews, ref string? failure)
    {
        if (change.PropertyName != nameof(model.PreviewImage) || model.PreviewImage is not { } bitmap) { return; }
        viewer.NativePixelWidth = model.PreviewPixelWidth;
        viewer.Source = bitmap;
        viewer.Measure(new Size(2500, 1500));
        viewer.Arrange(new Rect(0, 0, 2500, 1500));
        viewer.UpdateLayout();
        if (bitmap.PixelWidth < 3000) { previews++; }
        if (model.IsBusy && model.ProgressValue < 100 && bitmap.PixelWidth < 3000) { partialPreviews++; }
        if (!StackPreviewFits(model, viewer, image))
        {
            failure = $"Stack preview changed native dimensions or fitted size: {model.PreviewPixelWidth}, {image.Width} x {image.Height}.";
        }
    }

    private static void WaitForStackPreview(MainWindowViewModel model)
    {
        var frame = new DispatcherFrame();
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        timer.Tick += (_, _) => { if (!model.IsBusy || watch.Elapsed.TotalSeconds > 30) { frame.Continue = false; } };
        timer.Start();
        Dispatcher.PushFrame(frame);
        timer.Stop();
    }

    private static bool StackPreviewFits(MainWindowViewModel model, ImageViewport viewer, Image image)
    {
        double expectedWidth = Math.Min(2500, 3000 / System.Windows.Media.VisualTreeHelper.GetDpi(viewer).DpiScaleX);
        return model.PreviewPixelWidth == 3000 && Math.Abs(image.Width - expectedWidth) <= 1 && Math.Abs(image.Height - expectedWidth * .6) <= 1;
    }

    private sealed class StackPreviewDialogs : IDialogService
    {
        public string Error { get; private set; } = "";
        public string[] SelectImages() => [];
        public string? SelectFolder() => null;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => null;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => null;
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => Error = message;
    }
}


