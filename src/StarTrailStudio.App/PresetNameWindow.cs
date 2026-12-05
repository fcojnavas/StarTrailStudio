using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace StarTrailStudio.App;

public sealed class PresetNameWindow : Window
{
    private readonly TextBox _name;
    public string PresetName => _name.Text.Trim();

    public PresetNameWindow(string initialName)
    {
        SetResourceReference(TitleProperty, "PresetSaveTitle");
        SetResourceReference(BackgroundProperty, "PanelBackgroundBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        Width = 420;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        var panel = new StackPanel { Margin = new Thickness(16) };
        var help = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) };
        help.SetResourceReference(TextBlock.TextProperty, "PresetSaveHelp");
        panel.Children.Add(help);
        var label = new TextBlock { Margin = new Thickness(0, 0, 0, 5) };
        label.SetResourceReference(TextBlock.TextProperty, "PresetName");
        panel.Children.Add(label);
        _name = new TextBox { Text = initialName, MaxLength = 80, Padding = new Thickness(5) };
        _name.SetResourceReference(BackgroundProperty, "ControlBackgroundBrush");
        _name.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        _name.SetResourceReference(BorderBrushProperty, "BorderBrush");
        _name.SetResourceReference(TextBox.CaretBrushProperty, "PrimaryTextBrush");
        AutomationProperties.SetAutomationId(_name, "PresetNameInput");
        _name.SetResourceReference(AutomationProperties.NameProperty, "PresetName");
        panel.Children.Add(_name);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var cancel = new Button { IsCancel = true, MinWidth = 85, Margin = new Thickness(0, 0, 8, 0) };
        cancel.SetResourceReference(ContentControl.ContentProperty, "PresetCancel");
        AutomationProperties.SetAutomationId(cancel, "CancelPresetName");
        actions.Children.Add(cancel);
        var save = new Button { IsDefault = true, MinWidth = 85, IsEnabled = !string.IsNullOrWhiteSpace(initialName) };
        save.SetResourceReference(ContentControl.ContentProperty, "PresetSave");
        AutomationProperties.SetAutomationId(save, "SavePresetName");
        save.Click += (_, _) => DialogResult = true;
        _name.TextChanged += (_, _) => save.IsEnabled = !string.IsNullOrWhiteSpace(PresetName);
        actions.Children.Add(save);
        panel.Children.Add(actions);
        Content = panel;
        Loaded += (_, _) => { _name.Focus(); _name.SelectAll(); };
    }
}
