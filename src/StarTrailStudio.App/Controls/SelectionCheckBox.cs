using System.Windows.Controls;

namespace StarTrailStudio.App.Controls;
// Mixed is a summary, not a third choice: clicking it selects the whole group.
public sealed class SelectionCheckBox : CheckBox
{
    protected override void OnToggle() => SetCurrentValue(IsCheckedProperty, IsChecked != true);
}
