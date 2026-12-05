using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;

namespace StarTrailStudio.App.Controls;

internal static class CompactSelectionRow
{
    public static DockPanel Create(string label, ComboBox selection)
    {
        var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
        var caption = new TextBlock { Text = label };
        caption.SetResourceReference(FrameworkElement.StyleProperty, "CompactSliderLabel");
        selection.Margin = new Thickness(0);
        selection.MinWidth = 0;
        selection.VerticalAlignment = VerticalAlignment.Center;
        AutomationProperties.SetName(selection, label);
        AutomationProperties.SetLabeledBy(selection, caption);
        selection.SetBinding(FrameworkElement.ToolTipProperty, new Binding(selection.SelectedValuePath == "Tag" ? "SelectedItem.Content" : "SelectedItem") { Source = selection });
        row.Children.Add(caption);
        row.Children.Add(selection);
        return row;
    }
}
