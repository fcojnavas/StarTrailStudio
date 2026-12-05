using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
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
    private static Task RunHistogramClippingTestsAsync(bool review)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                TestClippingPixels();
                if (review) { ReviewHistogramClipping(app); }
                app.Shutdown();
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void TestClippingPixels()
    {
        byte[] pixels = [0, 0, 0, 255, 255, 255, 255, 255, 1, 2, 254, 255, 0, 25, 64, 255,
            8, 255, 33, 255, 0, 0, 0, 0, 255, 250, 240, 128, 254, 1, 42, 255];
        var source = BitmapSource.Create(4, 2, 144, 144, PixelFormats.Bgra32, null, pixels, 16);
        source.Freeze();
        byte[] shadows = [255, 0, 0, 255, 255, 255, 255, 255, 1, 2, 254, 255, 255, 0, 0, 255,
            8, 255, 33, 255, 0, 0, 0, 0, 255, 250, 240, 128, 254, 1, 42, 255];
        byte[] highlights = [0, 0, 0, 255, 0, 0, 255, 255, 1, 2, 254, 255, 0, 25, 64, 255,
            0, 0, 255, 255, 0, 0, 0, 0, 0, 0, 255, 128, 254, 1, 42, 255];
        var histogram = new RgbHistogram { Image = source };
        var viewport = new ImageViewport { Source = source };
        viewport.Measure(new Size(400, 200));
        viewport.Arrange(new Rect(0, 0, 400, 200));
        viewport.ShowActualSize();
        double zoom = viewport.ZoomPercentage;
        var displayed = (Image)((ScrollViewer)viewport.Children[0]).Content;
        foreach (var mode in new[] { ClippingPreviewMode.Shadows, ClippingPreviewMode.Highlights })
        {
            viewport.ClippingMode = mode;
            var preview = (BitmapSource)displayed.Source;
            AssertClippingPixels(preview, mode == ClippingPreviewMode.Shadows ? shadows : highlights);
            AssertClippingGeometry(preview);
            Assert(ReferenceEquals(viewport.Source, source) && ReferenceEquals(histogram.Image, source), "Clipping changed the image or histogram input.");
            Assert(Math.Abs(viewport.ZoomPercentage - zoom) < .001 && viewport.IsActualSize, "Clipping changed the zoom.");
        }
        viewport.ClippingMode = ClippingPreviewMode.None;
        Assert(ReferenceEquals(displayed.Source, source), "Releasing clipping did not restore the original bitmap.");
        AssertClippingPixels(source, pixels);
        viewport.ClippingMode = ClippingPreviewMode.Shadows;
        viewport.Source = null;
        Assert(displayed.Source is null, "Clearing the image retained an old clipping preview.");
        viewport.Source = source;
        AssertClippingPixels((BitmapSource)displayed.Source!, shadows);
        var rgb = BitmapSource.Create(2, 1, 96, 96, PixelFormats.Rgb24, null, new byte[] { 255, 4, 5, 1, 2, 3 }, 6);
        AssertClippingPixels(ClippingPreview.Create(rgb, ClippingPreviewMode.Highlights)!, [0, 0, 255, 255, 3, 2, 1, 255]);
        Assert(ClippingPreview.Create(null, ClippingPreviewMode.Highlights) is null, "A null source should retain no image.");
        Assert(ReferenceEquals(ClippingPreview.Create(source, ClippingPreviewMode.None), source), "Inactive clipping should retain the original source.");
    }

    private static void AssertClippingGeometry(BitmapSource preview)
    {
        Assert(preview.IsFrozen && preview.PixelWidth == 4 && preview.PixelHeight == 2, "Clipping changed dimensions or mutability.");
        Assert(Math.Abs(preview.DpiX - 144) < .001 && Math.Abs(preview.DpiY - 144) < .001, "Clipping changed the DPI.");
    }

    private static void AssertClippingPixels(BitmapSource bitmap, byte[] expected)
    {
        var actual = new byte[expected.Length];
        bitmap.CopyPixels(actual, bitmap.PixelWidth * 4, 0);
        Assert(actual.SequenceEqual(expected), "Clipping mask disagrees with the expected BGRA pixels.");
    }

    private static void ReviewHistogramClipping(Application app)
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.HistogramCheck", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            var model = new MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
            var pixels = new byte[640 * 360 * 4];
            for (int p = 0; p < pixels.Length; p += 4)
            {
                byte value = (byte)((p / 4 % 640) / 213 * 127);
                pixels[p] = pixels[p + 1] = pixels[p + 2] = value;
                pixels[p + 3] = 255;
            }
            // Ensure both clipped extremes and an unclipped middle region.
            for (int y = 0; y < 360; y++)
            {
                for (int x = 426; x < 640; x++)
                {
                    int p = (y * 640 + x) * 4;
                    pixels[p] = pixels[p + 1] = pixels[p + 2] = 255;
                }
            }
            string path = Path.Combine(directory, "clipping.png");
            codec.Encode(new PixelBuffer(640, 360, pixels), path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 640, PixelHeight = 360 }));
            var window = new MainWindow { DataContext = model, Title = "Histogram clipping check", Width = 1280, Height = 900 };
            model.SelectedFrame = model.Frames[0];
            var status = new TextBlock { Text = "Ready", VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Background = Brushes.Black, Foreground = Brushes.White, IsHitTestVisible = false };
            AutomationProperties.SetAutomationId(status, "HistogramClippingTestStatus");
            ((Grid)window.Content).Children.Add(status);
            var viewport = (ImageViewport)window.FindName("PhotoViewport");
            var image = (Image)((ScrollViewer)viewport.Children[0]).Content;
            int shadows = 0, highlights = 0, releases = 0;
            var held = new System.Diagnostics.Stopwatch();
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(ImageViewport.ClippingModeProperty, typeof(ImageViewport)).AddValueChanged(viewport, (_, _) =>
            {
                bool restored = ReferenceEquals(image.Source, viewport.Source);
                bool active = viewport.ClippingMode != ClippingPreviewMode.None;
                if (active == restored) { status.Text = "FAIL: preview state"; return; }
                if (active) { held.Restart(); } else { held.Stop(); }
                if (viewport.ClippingMode == ClippingPreviewMode.Shadows) { shadows++; }
                else if (viewport.ClippingMode == ClippingPreviewMode.Highlights) { highlights++; }
                else { releases++; }
                status.Text = $"Shadows={shadows}; Highlights={highlights}; Restored={releases}; Mode={viewport.ClippingMode}; HeldMs={held.ElapsedMilliseconds}";
            });
            window.Closed += (_, _) => app.Shutdown();
            app.Run(window);
        }
        finally { Directory.Delete(directory, true); }
    }
}
