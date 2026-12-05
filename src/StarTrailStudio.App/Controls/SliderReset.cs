using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace StarTrailStudio.App.Controls;

public static class SliderReset
{
    public static readonly DependencyProperty DefaultValueProperty = DependencyProperty.RegisterAttached(
        "DefaultValue", typeof(double), typeof(SliderReset), new PropertyMetadata(double.NaN, DefaultValueChanged));

    public static double GetDefaultValue(DependencyObject element) => (double)element.GetValue(DefaultValueProperty);
    public static void SetDefaultValue(DependencyObject element, double value) => element.SetValue(DefaultValueProperty, value);

    private static void DefaultValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not Control control || sender is not (Slider or NumericSlider)) { return; }
        control.PreviewMouseLeftButtonDown -= ResetOnDoubleClick;
        if (double.IsFinite((double)e.NewValue)) { control.PreviewMouseLeftButtonDown += ResetOnDoubleClick; }
    }

    private static bool IsSliderInput(DependencyObject? source)
    {
        while (source is Visual)
        {
            if (source is Slider) { return true; }
            source = VisualTreeHelper.GetParent(source);
        }
        return false;
    }

    private static void ResetOnDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount != 2 || sender is not Control { IsEnabled: true } control) { return; }
        if (control is NumericSlider && !IsSliderInput(e.OriginalSource as DependencyObject)) { return; }
        var property = control is Slider ? Slider.ValueProperty : NumericSlider.ValueProperty;
        control.SetCurrentValue(property, GetDefaultValue(control));
        e.Handled = true;
    }
}
