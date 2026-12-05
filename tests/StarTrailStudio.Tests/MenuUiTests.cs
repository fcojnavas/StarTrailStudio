using System.Windows;
using System.Windows.Controls;
using StarTrailStudio.Imaging;

using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task TestMenuCommandsAsync(bool review = false)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                var model = new MainWindowViewModel(new WpfImageCodec(), new DialogService(), new ProjectSessionService(System.IO.Path.GetFullPath("artifacts/menu-review/recovery.stproj")), new ThemeService(), new LanguageService());
                var window = new MainWindow { DataContext = model };
                window.Show();
                var root = (FrameworkElement)window.Content;
                root.Measure(new Size(1440, 900));
                root.Arrange(new Rect(0, 0, 1440, 900));
                root.UpdateLayout();
                foreach (var item in MenuItems((Menu)window.FindName("MainMenu"))) { item.ApplyTemplate(); }
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
                try
                {
                    foreach (string language in new[] { "es", "en" })
                    {
                        new LanguageService().Apply(language);
                        AssertViewportCommands(window);
                        AssertAboutDialog(language);
                        AssertMenuActions(window, model);
                        AssertProcessMenus(window, model);
                    }
                    if (review) { ReviewProcessMenu(app, window, model); }
                }
                finally
                {
                    window.DataContext = null;
                    window.Close();
                    app.Shutdown();
                }
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void AssertMenuActions(MainWindow window, MainWindowViewModel model)
    {
        var zoom = FindMenu(window, "ZoomMenu");
        typeof(MainWindowViewModel).GetProperty(nameof(MainWindowViewModel.PreviewImage))!.SetValue(model, null);
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(!zoom.IsEnabled, "Zoom must be disabled without an image.");
        model.SetFinalImage(new PixelBuffer(1, 1, [0, 0, 0, 255]));
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(zoom.IsEnabled, "Zoom must be available for a displayed image.");
        FindMenu(window, "TimelapseMenuItem").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(model.IsTimelapse && !FindMenu(window, "ProcessTrailsMenu").IsEnabled && Equals(FindMenu(window, "ProcessTimelapsePreviewMenuItem").Header, window.FindResource("GeneratePreview")), "Timelapse must enable its separate process group.");
        FindMenu(window, "TrailsMenuItem").RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(!model.IsTimelapse && Equals(FindMenu(window, "ProcessStackMenuItem").Header, window.FindResource("Stack")), "Trails menu must restore stacking.");
    }

    private static void AssertProcessMenus(MainWindow window, MainWindowViewModel model)
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StarTrailStudio.MenuTests", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        try
        {
            model.IsTimelapse = false;
            AssertProcessState(window, false, false, false, false);
            model.IsTimelapse = true;
            AssertProcessState(window, false, false, false, false);
            model.IsTimelapse = false;
            AddProcessMenuFrames(model, directory);
            AssertProcessState(window, true, true, false, false);
            model.Frames[1].IsIncluded = false;
            model.Frames[2].IsIncluded = false;
            AssertProcessState(window, false, false, false, false);
            model.IsTimelapse = true;
            AssertProcessState(window, false, false, true, true);
            Assert(model.StackCommand.CanExecute(null), "F5 must allow a one-frame timelapse preview.");
            model.Timelapse.Height = 0;
            model.StudioChanged("Timelapse.Height");
            AssertProcessState(window, false, false, true, false);
            model.Timelapse.First = 2;
            model.StudioChanged("Timelapse.First");
            AssertProcessState(window, false, false, false, false);
            model.Timelapse.First = 1;
            model.Timelapse.Height = 1080;
            model.StudioChanged("Timelapse.First");
            model.IsBusy = true;
            AssertProcessState(window, false, false, false, false);
            Assert(!model.CancelCommand.CanExecute(null), "Cancel must be disabled without a cancellable operation.");
            model.IsBusy = false;
            model.Frames[1].IsIncluded = true;
            model.Frames[1].Model.PixelWidth = 16;
            model.Frames[1].IsIncluded = false;
            model.Frames[1].IsIncluded = true;
            AssertProcessState(window, false, false, false, false);
            model.Frames[1].IsIncluded = false;
            model.Frames[0].IsIncluded = false;
            AssertProcessState(window, false, false, false, false);
        }
        finally
        {
            model.IsBusy = false;
            model.Frames.Clear();
            model.IsTimelapse = false;
            System.IO.Directory.Delete(directory, true);
        }
    }

    private static void AddProcessMenuFrames(MainWindowViewModel model, string directory)
    {
        var codec = new WpfImageCodec();
        for (int i = 0; i < 3; i++)
        {
            string path = System.IO.Path.Combine(directory, $"{i}.png");
            var pixels = new byte[8 * 8 * 4];
            for (int p = 0; p < pixels.Length; p += 4) { pixels[p] = pixels[p + 1] = pixels[p + 2] = 80; pixels[p + 3] = 255; }
            codec.Encode(new PixelBuffer(8, 8, pixels), path);
            model.Frames.Add(new FrameItemViewModel(new StarTrailStudio.Core.Models.ImageFrame { FilePath = path, PixelWidth = 8, PixelHeight = 8 }));
        }
    }

    private static void AssertProcessState(MainWindow window, bool detect, bool stack, bool preview, bool mp4)
    {
        var process = FindMenu(window, "ProcessMenu");
        process.IsSubmenuOpen = true;
        var trails = FindMenu(window, "ProcessTrailsMenu");
        trails.IsSubmenuOpen = trails.IsEnabled;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(trails.IsEnabled == (detect || stack), "Trails submenu must be disabled when none of its actions can execute.");
        Assert((trails.IsEnabled && FindMenu(window, "ProcessDetectMenuItem").IsEnabled) == detect, "Detection availability disagrees with usable included frames and the active module.");
        Assert((trails.IsEnabled && FindMenu(window, "ProcessStackMenuItem").IsEnabled) == stack, "Stack availability disagrees with usable included frames and the active module.");
        trails.IsSubmenuOpen = false;
        var timelapse = FindMenu(window, "ProcessTimelapseMenu");
        timelapse.IsSubmenuOpen = timelapse.IsEnabled;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(timelapse.IsEnabled == (preview || mp4), "Timelapse submenu must be disabled when none of its actions can execute.");
        Assert((timelapse.IsEnabled && FindMenu(window, "ProcessTimelapsePreviewMenuItem").IsEnabled) == preview, "Preview availability disagrees with the timelapse inputs.");
        Assert((timelapse.IsEnabled && FindMenu(window, "ProcessTimelapseMp4MenuItem").IsEnabled) == mp4, "MP4 availability disagrees with the timelapse output size.");
        var sequence = FindMenu(window, "ProcessTimelapseSequenceMenu");
        sequence.IsSubmenuOpen = sequence.IsEnabled;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        foreach (string format in new[] { "Png", "Jpeg", "Tiff" })
        {
            Assert((timelapse.IsEnabled && sequence.IsEnabled && FindMenu(window, "ProcessTimelapse" + format + "MenuItem").IsEnabled) == preview, "Sequence export availability disagrees with the timelapse inputs.");
        }
        process.IsSubmenuOpen = false;
    }

    private static void ReviewProcessMenu(Application app, MainWindow window, MainWindowViewModel model)
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StarTrailStudio.MenuReview", Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        try
        {
            new LanguageService().Apply("es");
            // Start empty to inspect the initial menu state without loading user data.
            window.Title = "Process menu check";
            window.Closed += (_, _) => app.Shutdown();
            app.Run(window);
        }
        finally { model.Frames.Clear(); System.IO.Directory.Delete(directory, true); }
    }

    private static MenuItem FindMenu(MainWindow window, string automationId)
    {
        return MenuItems((Menu)window.FindName("MainMenu")).Single(item => System.Windows.Automation.AutomationProperties.GetAutomationId(item) == automationId);
    }

    private static IEnumerable<MenuItem> MenuItems(ItemsControl parent)
    {
        foreach (var item in parent.Items.OfType<MenuItem>())
        {
            yield return item;
            foreach (var child in MenuItems(item)) { yield return child; }
        }
    }
}
