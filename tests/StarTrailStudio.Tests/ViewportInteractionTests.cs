using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task TestViewportInteractionAsync(bool review)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            Application? app = null;
            MainWindow? window = null;
            try
            {
                app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                var model = new MainWindowViewModel(new WpfImageCodec(), new DialogService(), new ProjectSessionService(Path.GetFullPath("artifacts/viewport-review/recovery.stproj")), new ThemeService(), new LanguageService());
                window = new MainWindow { DataContext = model, Title = "Viewport interaction check" };
                window.Show();
                TestImageViewportOnUiThread(window);
                AssertManualViewportClick();
                if (review) { ReviewViewportInteraction(app, window, model); }
                completion.SetResult();
            }
            catch (Exception error) { completion.SetException(error); }
            finally { window?.Close(); app?.Shutdown(); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void AssertManualViewportClick()
    {
        var viewer = new ImageViewport { Source = new WpfImageCodec().ToBitmapSource(new PixelBuffer(2400, 1600, new byte[2400 * 1600 * 4])) };
        var scroll = (ScrollViewer)viewer.Children[0];
        var image = (Image)scroll.Content;
        void Layout()
        {
            viewer.Measure(new Size(500, 300));
            viewer.Arrange(new Rect(0, 0, 500, 300));
            viewer.UpdateLayout();
        }
        void Click()
        {
            var down = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent };
            typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!.SetValue(down, 1);
            image.RaiseEvent(down);
            image.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
            Layout();
        }
        Layout();
        Cursor zoomCursor = image.Cursor;
        Assert(zoomCursor != Cursors.Arrow && zoomCursor != Cursors.Hand, "A fitted photo below 100% needs the zoom-in cursor.");
        Click();
        Assert(viewer.IsActualSize && Numeric.NearlyEqual(viewer.ZoomPercentage, 100) && image.Cursor == Cursors.Hand, "A fitted photo must zoom to 100% on a single click.");
        Click();
        Assert(viewer.IsActualSize && Numeric.NearlyEqual(viewer.ZoomPercentage, 100), "A single click at 100% must keep the scale.");
        foreach (bool aboveActualSize in new[] { false, true })
        {
            viewer.ShowActualSize();
            if (aboveActualSize) { viewer.ZoomIn(); } else { viewer.ZoomOut(); }
            Layout();
            Assert(ReferenceEquals(image.Cursor, zoomCursor), "Manual scales other than 100% need the zoom-in cursor.");
            double offset = scroll.HorizontalOffset;
            viewer.BeginPan(new Point(100, 100));
            viewer.PanTo(new Point(50, 50));
            Layout();
            Assert(Math.Abs(scroll.HorizontalOffset - offset) < .001, "The zoom-in cursor must not initiate a pan.");
            Click();
            Assert(viewer.IsActualSize && Numeric.NearlyEqual(viewer.ZoomPercentage, 100) && image.Cursor == Cursors.Hand, "A click from a manual scale must reset to 100%, even when already in manual mode.");
        }
        viewer.FitToWindow();
        Layout();
        Assert(ReferenceEquals(image.Cursor, zoomCursor), "Returning to fit must restore the zoom-in cursor.");
        viewer.Source = null;
        Assert(image.Cursor == Cursors.Arrow, "An empty viewport must restore the arrow cursor.");
    }

    private static void ReviewViewportInteraction(Application app, MainWindow window, MainWindowViewModel model)
    {
        var pixels = new PixelBuffer(2400, 1600, new byte[2400 * 1600 * 4]);
        for (int y = 0; y < pixels.Height; y++)
        {
            for (int x = 0; x < pixels.Width; x++)
            {
                int index = (y * pixels.Width + x) * 4;
                pixels.Pixels[index] = (byte)(x / 10 % 256);
                pixels.Pixels[index + 1] = (byte)(y / 7 % 256);
                pixels.Pixels[index + 2] = (byte)((x / 100 + y / 100) % 2 == 0 ? 180 : 60);
                pixels.Pixels[index + 3] = 255;
            }
        }
        model.SetFinalImage(pixels);
        var viewer = (ImageViewport)window.FindName("PhotoViewport");
        var scroll = (ScrollViewer)viewer.Children[0];
        var image = (Image)scroll.Content;
        // Expose the live interaction state only in this synthetic UI review fixture.
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };
        timer.Tick += (_, _) => AutomationProperties.SetName(image, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"Zoom={viewer.ZoomPercentage:0.###};Cursor={(image.Cursor == Cursors.Hand ? "Hand" : "ZoomIn")};X={scroll.HorizontalOffset:0.###};Y={scroll.VerticalOffset:0.###}"));
        timer.Start();
        window.Closed += (_, _) => app.Shutdown();
        try { app.Run(window); }
        finally { timer.Stop(); }
    }
}
