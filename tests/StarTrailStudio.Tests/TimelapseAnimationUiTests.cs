using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    internal static Task TimelapseAnimationUi()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            var window = new Window { Title = "Timelapse animation validation", Width = 1280, Height = 850 };
            window.Loaded += async (_, _) =>
            {
                try { await VerifyAnimationWindow(window); completion.SetResult(); }
                catch (Exception ex) { completion.SetException(ex); }
                finally { window.Close(); app.Shutdown(); }
            };
            app.Run(window);
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static async Task VerifyAnimationWindow(Window window)
    {
        string directory = Path.Combine(Path.GetTempPath(), "animation-ui-" + Guid.NewGuid().ToString("N"));
        var languages = new LanguageService();
        var model = new MainWindowViewModel(new WpfImageCodec(), new ReviewVersionDialogs(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), languages);
        try
        {
            await TimelapseAnimationTests.Review(directory);
            await model.OpenProjectFileAsync(Path.Combine(directory, "animation.stproj"));
            model.IsTimelapse = true;
            var controls = new StudioControls { Video = true, DataContext = model };
            window.Content = controls;
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            VerifyAnimationControlBindings(controls, model);
            await model.GenerateVideoAsync("preview");
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            await WaitAnimationUiGate();
            Assert(model.CanPlayVideo && model.VideoCount == 9 && model.VideoMaximum == 8, "UI preview did not publish the output timeline.");
            AnimationControl<Button>(controls, "TimelapseCheckpoint50").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(model.VideoPosition == 4, "50% checkpoint included intro or hold frames.");
            AnimationControl<Button>(controls, "TimelapseCheckpoint100").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert(model.VideoPosition == 5, "Final checkpoint did not select the completed growth.");
            var duration = AnimationControl<TextBox>(controls, "Timelapse_GrowthSeconds");
            duration.Text = "0";
            duration.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
            await window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle);
            Assert(!model.CanPlayVideo && model.TimelapseSummary.Contains("16"), "Editing duration failed to invalidate preview and refresh frame count.");
            VerifyAnimationLanguages(window, model, languages);
        }
        finally
        {
            model.ClearVideoPreview();
            window.Content = null;
            if (Directory.Exists(directory)) { Directory.Delete(directory, true); }
        }
    }

    private static T AnimationControl<T>(DependencyObject root, string id) where T : FrameworkElement =>
        Descendants(root).OfType<T>().Single(c => AutomationProperties.GetAutomationId(c) == id);

    private static async Task WaitAnimationUiGate()
    {
        if (Environment.GetEnvironmentVariable("STARTRAIL_ANIMATION_UI_GATE") is not { Length: > 0 } gate) { return; }
        Console.WriteLine("Animation UI ready for WinApp; release file: " + gate);
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        while (!File.Exists(gate)) { await Task.Delay(100, timeout.Token); }
    }

    private static void VerifyAnimationControlBindings(StudioControls controls, MainWindowViewModel model)
    {
        foreach (var section in Descendants(controls).OfType<Expander>()) { section.IsExpanded = true; }
        controls.UpdateLayout();
        var tail = AnimationControl<ComboBox>(controls, "Timelapse_CometTail");
        var duration = AnimationControl<TextBox>(controls, "Timelapse_GrowthSeconds");
        Assert(tail.IsEnabled && duration.IsEnabled, "Accumulative comet controls are disabled.");
        var mode = AnimationControl<ComboBox>(controls, "Timelapse_Mode");
        mode.SelectedValue = TimelapseMode.Normal;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(!tail.IsEnabled && !duration.IsEnabled, "Normal mode enabled trail-only controls.");
        mode.SelectedValue = TimelapseMode.Accumulative;
        tail.SelectedValue = CometTailMode.Proportional;
        Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.DataBind);
        Assert(model.Timelapse.CometTail == CometTailMode.Proportional && model.VideoCometProportional, "Tail selector did not update the model.");
        tail.SelectedValue = CometTailMode.Fixed;
    }

    private static void VerifyAnimationLanguages(Window window, MainWindowViewModel model, LanguageService languages)
    {
        foreach (string language in new[] { "es", "en" })
        {
            languages.Apply(language);
            var localized = new StudioControls { Video = true, DataContext = model };
            window.Content = localized;
            localized.UpdateLayout();
            string name = AutomationProperties.GetName(AnimationControl<TextBox>(localized, "Timelapse_GrowthSeconds"));
            Assert(name == (language == "es" ? "Crecimiento (s; 0 = automático)" : "Growth (s; 0 = automatic)"), "Timing control is not localized.");
            Assert(model.Timelapse.CometTail == CometTailMode.Fixed && Math.Abs(model.Timelapse.CometMinimum - 15) < .0001, "Changing language lost comet settings.");
        }
    }
}
