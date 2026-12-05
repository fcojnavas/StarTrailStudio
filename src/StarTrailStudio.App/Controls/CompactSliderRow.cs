using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace StarTrailStudio.App.Controls;

public static class CompactSliderRow
{
    public static readonly DependencyProperty CommitOnEnterProperty = DependencyProperty.RegisterAttached("CommitOnEnter", typeof(bool), typeof(CompactSliderRow), new PropertyMetadata(false, EntryChanged));
    public static bool GetCommitOnEnter(DependencyObject element) => (bool)element.GetValue(CommitOnEnterProperty);
    public static void SetCommitOnEnter(DependencyObject element, bool value) => element.SetValue(CommitOnEnterProperty, value);

    private static void EntryChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        if (sender is not TextBox box) { return; }
        if ((bool)e.NewValue) { box.KeyDown += OnEntryKeyDown; }
        else { box.KeyDown -= OnEntryKeyDown; }
    }

    private static void OnEntryKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
    {
        var binding = ((TextBox)sender).GetBindingExpression(TextBox.TextProperty);
        if (e.Key == System.Windows.Input.Key.Enter) { binding?.UpdateSource(); e.Handled = true; }
        else if (e.Key == System.Windows.Input.Key.Escape) { binding?.UpdateTarget(); e.Handled = true; }
    }

    public static DockPanel Create(string label, Slider slider, string format = "0")
    {
        var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
        var caption = new TextBlock { Text = label };
        caption.SetResourceReference(FrameworkElement.StyleProperty, "CompactSliderLabel");
        var number = new TextBox();
        number.SetResourceReference(FrameworkElement.StyleProperty, "CompactSliderValue");
        number.SetBinding(TextBox.TextProperty, new Binding(nameof(Slider.Value)) { Source = slider, Mode = BindingMode.TwoWay, StringFormat = format, ConverterCulture = System.Globalization.CultureInfo.CurrentCulture, ValidatesOnExceptions = true });
        AutomationProperties.SetName(number, label);
        AutomationProperties.SetName(slider, label);
        DockPanel.SetDock(number, Dock.Right);
        row.Children.Add(caption);
        row.Children.Add(number);
        slider.Margin = new Thickness(0, 0, 5, 0);
        slider.VerticalAlignment = VerticalAlignment.Center;
        slider.Width = double.NaN;
        row.Children.Add(slider);
        return row;
    }
}
