using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static bool IsViewportTest(string[] args) => args is ["--stack-preview-tests" or "--timelapse-playback-tests" or "--priority-project-tests" or "--priority-ui" or "--linear-trails-tests" or "--ground-stacking-tests" or "--menu-tests" or "--process-menu-ui" or "--histogram-clipping-tests" or "--histogram-clipping-ui"];

    private static async Task RunViewportTestAsync(string name)
    {
        if (name.StartsWith("--histogram-clipping", StringComparison.Ordinal)) { await RunHistogramClippingTestsAsync(name == "--histogram-clipping-ui"); Console.WriteLine("Histogram clipping tests passed."); return; }
        if (name is "--menu-tests" or "--process-menu-ui") { await TestMenuCommandsAsync(name == "--process-menu-ui"); Console.WriteLine("Menu tests passed."); return; }
        if (name == "--ground-stacking-tests") { await RunGroundStackingTestsAsync(); return; }
        if (name == "--linear-trails-tests") { await RunLinearTrailsTestsAsync(); return; }
        if (name is "--priority-project-tests" or "--priority-ui") { await RunPriorityProjectTestsAsync(name == "--priority-ui"); Console.WriteLine("Project protection checks passed."); return; }
        if (name == "--timelapse-playback-tests")
        {
            await TestTimelapsePlaybackAsync();
            Console.WriteLine("Timelapse playback tests passed.");
        }
        else
        {
            await TestStackPreviewViewportAsync();
            Console.WriteLine("Stack preview viewport tests passed.");
        }
    }

    private static void CreatePlaybackFrames(MainWindowViewModel model, WpfImageCodec codec, string directory)
    {
        for (int frame = 0; frame < 4; frame++)
        {
            var data = new byte[64 * 64 * 4];
            for (int pixel = 0; pixel < data.Length; pixel += 4)
            {
                data[pixel] = data[pixel + 1] = data[pixel + 2] = (byte)(20 + frame * 40);
                data[pixel + 3] = 255;
            }
            string path = Path.Combine(directory, $"{frame}.png");
            codec.Encode(new PixelBuffer(64, 64, data), path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 64, PixelHeight = 64 }));
        }
    }

    private static Task TestTimelapsePlaybackAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            LoadTestResources(app);
            app.Startup += async (_, _) =>
            {
                string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
                MainWindowViewModel? model = null;
                Window? window = null;
                try
                {
                    Directory.CreateDirectory(directory);
                    var codec = new WpfImageCodec();
                    var dialogs = new StackPreviewDialogs();
                    model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
                    CreatePlaybackFrames(model, codec, directory);
                    model.IsTimelapse = true;
                    model.Timelapse.Height = 0;
                    window = new MainWindow { DataContext = model, Width = 1060, Height = 680 };
                    window.Show();
                    window.UpdateLayout();
                    var play = PlaybackButton(window);
                    Assert(play.IsVisible && !play.IsEnabled, "Play must be visible but disabled before a preview exists.");
                    await CheckTimelapsePhotoSelection(window, model);
                    Assert(PreviewHint(window).IsVisible && PreviewHint(window).Text.Contains("«Previsualizar»", StringComparison.Ordinal) && PreviewHint(window).Text.Contains("«Exportar MP4…»", StringComparison.Ordinal), "Missing video preview must show a localized hint.");
                    await model.GenerateVideoAsync("preview");
                    window.UpdateLayout();
                    Assert(dialogs.Error.Length == 0 && model.VideoCount == 4 && model.VideoPreview is not null, $"Preview generation failed: {dialogs.Error}");
                    Assert(play.IsEnabled && model.CanPlayVideo, "Successful preview did not enable playback.");
                    Assert(ReferenceEquals(TimelapseViewer(window).Source, model.VideoPreview), "Generated video must take precedence over the selected photo.");
                    Assert(!PreviewHint(window).IsVisible, "A generated video must hide the preview hint.");
                    Assert(AutomationProperties.GetName(play) == "Reproducir", "Play label must be explicit in Spanish.");
                    Assert(model.StatusText.Contains("Reproducir", StringComparison.Ordinal), "Completion must explain how to play the preview.");
                    await CheckPlaybackInteraction(window, model, play);
                    completion.SetResult();
                }
                catch (Exception error) { completion.SetException(error); }
                finally
                {
                    window?.Close();
                    model?.ClearVideoPreview();
                    if (Directory.Exists(directory)) { Directory.Delete(directory, true); }
                    app.Shutdown();
                }
            };
            app.Run();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static Button PlaybackButton(Window window) => Descendants(window).OfType<Button>().Single(button => AutomationProperties.GetAutomationId(button) == "TimelapsePlayPause");

    private static Image TimelapseViewer(Window window) => Descendants(window).OfType<Image>().Single(image => AutomationProperties.GetAutomationId(image) == "TimelapseViewer");

    private static TextBlock PreviewHint(Window window) => Descendants(window).OfType<TextBlock>().Single(text => AutomationProperties.GetAutomationId(text) == "TimelapsePreviewHint");

    private static async Task CheckTimelapsePhotoSelection(Window window, MainWindowViewModel model)
    {
        Assert(!model.DisplayFrames.Any(frame => frame.IsFinalImage), "Photo preview must work without a prior stack.");
        var list = (ListBox)window.FindName("FrameList");
        System.Windows.Media.ImageSource? previous = null;
        for (int index = 0; index < 2; index++)
        {
            list.SelectedItem = model.Frames[index];
            await model.LoadSelectedPreviewAsync(model.Frames[index]);
            window.UpdateLayout();
            var viewer = TimelapseViewer(window);
            Assert(viewer.IsVisible && viewer.Source is not null && ReferenceEquals(viewer.Source, model.PreviewImage), "Timelapse must show the selected photo before generating a video.");
            Assert(!ReferenceEquals(previous, viewer.Source), "Changing the selected photo must update the Timelapse viewer.");
            var pixels = new byte[64 * 64 * 4];
            ((System.Windows.Media.Imaging.BitmapSource)viewer.Source!).CopyPixels(pixels, 64 * 4, 0);
            Assert(pixels[0] == 20 + index * 40, "Timelapse displayed pixels from the wrong photo.");
            previous = viewer.Source;
        }
    }

    private static async Task CheckPlaybackInteraction(Window window, MainWindowViewModel model, Button play)
    {
        foreach (double height in new[] { 680d, 900d })
        {
            window.Height = height;
            window.UpdateLayout();
            play = PlaybackButton(window); // Layout may rebuild controls after the asynchronous preview completes.
            var position = play.TransformToAncestor(window).Transform(new Point());
            Assert(position.Y >= 0 && position.Y + play.ActualHeight <= window.ActualHeight, "Playback button falls outside the window.");
        }
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        Assert(AutomationProperties.GetName(play) == "Pausar", "Playing must display Pause.");
        for (int attempt = 0; model.VideoPosition == 0 && attempt < 100; attempt++) { await Task.Delay(10); }
        Assert(model.VideoPosition > 0, "Play did not advance the preview.");
        play.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        int paused = model.VideoPosition;
        await Task.Delay(120);
        Assert(model.VideoPosition == paused && AutomationProperties.GetName(play) == "Reproducir", "Pause did not stop playback and restore Play.");
        model.EnglishCommand.Execute(null);
        window.UpdateLayout();
        play = PlaybackButton(window);
        Assert(AutomationProperties.GetName(play) == "Play", "Play must localize to English.");
        model.Timelapse.Exposure = .5;
        model.StudioChanged("Timelapse.Exposure");
        Assert(!model.CanPlayVideo && !play.IsEnabled, "Changed settings must disable stale playback.");
        await model.GenerateVideoAsync("preview");
        window.UpdateLayout();
        play = PlaybackButton(window);
        Assert(model.CanPlayVideo && play.IsEnabled, "Regenerating the preview must restore playback.");
        model.ClearVideoPreview();
        window.UpdateLayout();
        play = PlaybackButton(window);
        Assert(!model.CanPlayVideo && !play.IsEnabled, "Clearing the preview must disable playback.");
        Assert(ReferenceEquals(TimelapseViewer(window).Source, model.PreviewImage), "Clearing the video must restore the selected photo.");
        Assert(PreviewHint(window).IsVisible && PreviewHint(window).Text.Contains("“Preview”", StringComparison.Ordinal), "Clearing the preview must restore the hint in the active language.");
        Assert(PreviewHint(window).Text.Contains("“Export MP4…”", StringComparison.Ordinal), "The hint must also name the export button.");
    }
}
