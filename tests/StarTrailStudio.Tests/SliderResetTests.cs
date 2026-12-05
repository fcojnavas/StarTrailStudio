using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using StarTrailStudio.App;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static (string Name, Func<Task> Run)[] SliderResetTestCases() =>
    [
        ("Sliders double click resets defaults and preserves bindings", TestSliderResetAsync)
    ];

    private static Task TestSliderResetAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                AssertSliderResetBindings();
                AssertMaskSliderReset();
                var model = new MainWindowViewModel(new WpfImageCodec(), new DialogService(), new ProjectSessionService(), new ThemeService(), new LanguageService());
                var window = new MainWindow { DataContext = model };
                window.Show(); window.UpdateLayout();
                foreach (bool video in new[] { false, true })
                {
                    var studio = new StudioControls { Video = video, DataContext = model };
                    var host = new Window { Content = studio, Width = 600, Height = 900 };
                    host.Show(); host.UpdateLayout();
                    foreach (var section in ResetDescendants(studio).OfType<Expander>().ToArray()) { section.IsExpanded = true; }
                    host.UpdateLayout();
                    var numeric = ResetDescendants(studio).OfType<NumericSlider>().ToArray();
                    Assert(numeric.Length >= 6 && numeric.All(n => double.IsFinite(SliderReset.GetDefaultValue(n))), "Every studio slider must define a reset value. Video=" + video + " Count=" + numeric.Length);
                    foreach (var control in numeric)
                    {
                        var slider = ResetDescendants(control).OfType<Slider>().Single();
                        string id = AutomationProperties.GetAutomationId(slider);
                        double expected = SliderExpectedDefault(id);
                        Assert(Math.Abs(SliderReset.GetDefaultValue(control) - expected) < 1e-9, "Unexpected default for " + id);
                    }
                    host.Close();
                }
                Assert(Math.Abs(SliderReset.GetDefaultValue((Slider)window.FindName("ViewerBackgroundSlider"))) < 1e-9, "Viewer background default must be black.");
                Assert(Math.Abs(SliderReset.GetDefaultValue((Slider)window.FindName("CumulativeEverySlider")) - 1) < 1e-9, "Cumulative output default must be one frame.");
                Assert(Math.Abs(SliderReset.GetDefaultValue((Slider)window.FindName("CometLengthSlider")) - 70) < 1e-9, "Comet length default must be 70.");
                var export = new ExportDialog(System.IO.Path.GetTempPath(), "reset-test", ImageExportFormat.Jpeg, 50);
                var quality = (Slider)export.FindName("QualitySlider");
                Assert(Math.Abs(SliderReset.GetDefaultValue(quality) - 90) < 1e-9, "JPEG reset must use its default, even when opened with another quality.");
                RaiseResetClick(quality, 2);
                Assert(Math.Abs(quality.Value - 90) < 1e-9, "JPEG double click must reset the value.");
                export.Close(); window.Close(); app.Shutdown();
                completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static void AssertMaskSliderReset()
    {
        var image = System.Windows.Media.Imaging.BitmapSource.Create(16, 16, 96, 96, PixelFormats.Bgra32, null, new byte[16 * 16 * 4], 16 * 4);
        var original = new SkyMask { Feather = .027 };
        var editor = new MaskEditorWindow(image, original);
        editor.Show(); editor.UpdateLayout();
        var sliders = ResetDescendants(editor).OfType<Slider>().ToArray();
        var radius = sliders.Single(s => AutomationProperties.GetAutomationId(s) == "MaskBrushRadius");
        var feather = sliders.Single(s => AutomationProperties.GetAutomationId(s) == "MaskFeather");
        radius.Value = .08; RaiseResetClick(radius, 2);
        RaiseResetClick(feather, 2);
        Assert(Math.Abs(radius.Value - .02) < 1e-9, "Brush radius must reset to its tool default.");
        Assert(Math.Abs(feather.Value - .003) < 1e-9 && Math.Abs(editor.Result.Feather - .003) < 1e-9, "Feather reset must update both the thumb and the editable mask.");
        Assert(Math.Abs(original.Feather - .027) < 1e-9, "Mask reset must not change the input mask before accepting the editor.");
        editor.Close();
    }

    private static double SliderExpectedDefault(string id) => id switch
    {
        "Advanced_SkyNoise_RadiusSlider" => 2,
        "Advanced_SkyNoise_StrengthSlider" or "ActiveLightPollution_StrengthSlider" => 60,
        "ActiveLightPollution_Mask_FeatherSlider" => .02,
        "Timelapse_StepSlider" => 1,
        "Timelapse_WindowSlider" => 30,
        "Timelapse_SmoothingRadiusSlider" => 10,
        "Develop_TemperatureKelvinSlider" => 6500,
        _ => CometExpectedDefault(id)
    };

    private static double CometExpectedDefault(string id) => id switch
    {
        "Timelapse_CometLengthSlider" => new TimelapseSettings().CometLength,
        "Timelapse_CometTailFramesSlider" => new TimelapseSettings().CometTailFrames,
        "Timelapse_CometSoftnessSlider" => new TimelapseSettings().CometSoftness,
        _ => 0
    };

    private static void AssertSliderResetBindings()
    {
        var values = new DevelopSettings { Exposure = 3, CaptureTemperature = 5374, KelvinTemperature = 9000 };
        var slider = new Slider { Minimum = -5, Maximum = 5 };
        slider.SetBinding(Slider.ValueProperty, new Binding(nameof(values.Exposure)) { Source = values, Mode = BindingMode.TwoWay });
        SliderReset.SetDefaultValue(slider, 0);
        RaiseResetClick(slider, 1);
        Assert(Math.Abs(values.Exposure - 3) < 1e-9, "Single clicks must not reset values.");
        RaiseResetClick(slider, 2);
        Assert(Math.Abs(values.Exposure - 0) < 1e-9 && BindingOperations.IsDataBound(slider, Slider.ValueProperty), "Reset must update the source and retain the binding.");
        slider.SetCurrentValue(Slider.ValueProperty, 2d);
        Assert(Math.Abs(values.Exposure - 2) < 1e-9, "Dragging after reset must still update the source.");
        slider.IsEnabled = false; RaiseResetClick(slider, 2);
        Assert(Math.Abs(values.Exposure - 2) < 1e-9, "Disabled sliders must not reset.");
        var numeric = new NumericSlider("Temperature", 2000, 25000, 10, 25000);
        numeric.SetBinding(NumericSlider.ValueProperty, new Binding(nameof(values.TemperatureKelvin)) { Source = values, Mode = BindingMode.TwoWay });
        numeric.SetBinding(SliderReset.DefaultValueProperty, new Binding(nameof(values.CaptureTemperature)) { Source = values, TargetNullValue = ColorTemperature.Reference });
        var temperatureSlider = LayoutResetSlider(numeric);
        RaiseResetClick(ResetDescendants(numeric).OfType<TextBox>().Single(), 2);
        Assert(Math.Abs(values.TemperatureKelvin - 9000) < 1e-9, "Double clicking the numeric entry must keep normal text selection behavior.");
        RaiseResetClick(temperatureSlider, 2);
        Assert(Math.Abs(numeric.Value - 5374) < 1e-9 && Math.Abs(values.TemperatureKelvin - 5374) < 1e-9, "Capture temperature must reset exactly without rounding to the slider tick.");
        var expanded = new NumericSlider("Window", 1, 240, 1);
        SliderReset.SetDefaultValue(expanded, 30);
        expanded.Value = 900;
        var inner = LayoutResetSlider(expanded);
        RaiseResetClick(inner, 2);
        Assert(Math.Abs(expanded.Value - 30) < 1e-9 && Math.Abs(inner.Value - 30) < 1e-9 && Math.Abs(inner.Maximum - 240) < 1e-9, "Reset must restore value, thumb and the expanded range.");
    }

    private static Slider LayoutResetSlider(NumericSlider control)
    {
        control.Measure(new Size(400, 40)); control.Arrange(new Rect(0, 0, 400, 40)); control.UpdateLayout();
        return ResetDescendants(control).OfType<Slider>().Single();
    }

    private static void RaiseResetClick(UIElement target, int count)
    {
        var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.PreviewMouseDownEvent };
        typeof(MouseButtonEventArgs).GetProperty(nameof(MouseButtonEventArgs.ClickCount))!.SetValue(args, count);
        target.RaiseEvent(args);
    }

    private static IEnumerable<DependencyObject> ResetDescendants(DependencyObject root)
    {
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in ResetDescendants(child)) { yield return nested; }
        }
    }
}
