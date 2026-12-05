using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Media;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Controls;

public sealed partial class ImageViewport
{
    private void BuildMaskToolbar()
    {
        SliderReset.SetDefaultValue(_maskFeather, _maskModel?.IsEditingLightPollutionMask == true ? new LightPollutionSettings().Mask.Feather : new SkyMask().Feather);
        int mode = Math.Max(0, _maskMode.SelectedIndex);
        _maskTools.Children.Clear();
        foreach (var control in new FrameworkElement[] { _maskMode, _maskRadius, _maskFeather })
        {
            if (control.Parent is Panel parent) { parent.Children.Remove(control); }
        }
        _maskMode.ItemsSource = new[] { MaskText("Polígono", "Polygon"), MaskText("Pincel añadir", "Add brush"), MaskText("Pincel borrar", "Erase brush") };
        _maskMode.SelectedIndex = mode;
        _maskMode.Width = 120;
        _maskMode.Margin = new Thickness(4, 0, 4, 0);
        _maskMode.VerticalAlignment = VerticalAlignment.Center;
        _maskMode.ToolTip = MaskText("Herramienta de selección", "Selection tool");
        AutomationProperties.SetName(_maskMode, MaskText("Herramienta de selección", "Selection tool"));
        _maskMode.SetResourceReference(StyleProperty, "CandidateComboBox");
        _maskTools.Children.Add(_maskMode);
        _maskTools.Children.Add(MaskSliderField(MaskText("Radio", "Radius"), _maskRadius));
        _maskTools.Children.Add(MaskSliderField(MaskText("Suavizado", "Feather"), _maskFeather));
        _maskTools.Children.Add(BuildMaskActions());
        if (_maskModel is { IsEditingLightPollutionMask: false, IsEditingStackingMask: false }) { _maskTools.Children.Add(BuildMaskScope()); }
        var confirmation = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
        confirmation.Children.Add(MaskIcon("Descartar selección", "Discard selection", "DevelopSelectionDiscard", "\uE711", () => _maskModel?.DiscardDevelopSelection()));
        var apply = MaskIcon("Aceptar selección", "Apply selection", "DevelopSelectionApply", "\uE73E", CommitMaskSelection);
        apply.SetResourceReference(Control.BackgroundProperty, "AccentBrush");
        apply.SetResourceReference(Control.BorderBrushProperty, "AccentBrush");
        apply.Foreground = Brushes.White;
        confirmation.Children.Add(apply);
        _maskTools.Children.Add(confirmation);
    }

    private static StackPanel MaskSliderField(string label, Slider slider)
    {
        var row = CompactSliderRow.Create(label, slider, "0.###");
        row.Children.Remove(row.Children.OfType<TextBlock>().Single());
        var number = row.Children.OfType<TextBox>().Single();
        number.Width = 36;
        number.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = slider });
        row.Margin = new Thickness(0);
        var field = new StackPanel { Width = 110, Height = 36, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = label };
        var caption = new TextBlock { Text = label, FontSize = 10 };
        caption.SetResourceReference(TextBlock.ForegroundProperty, "SecondaryTextBrush");
        field.Children.Add(caption);
        field.Children.Add(row);
        caption.SetBinding(IsEnabledProperty, new Binding(nameof(IsEnabled)) { Source = slider });
        return field;
    }

    private static Button MaskIcon(string es, string en, string id, string glyph, Action action)
    {
        var label = MaskText(es, en);
        var button = new Button { Content = glyph, ToolTip = label, VerticalAlignment = VerticalAlignment.Center };
        button.SetResourceReference(StyleProperty, "IconButton");
        AutomationProperties.SetAutomationId(button, id);
        AutomationProperties.SetName(button, label);
        button.Click += (_, _) => action();
        return button;
    }

    private StackPanel BuildMaskActions()
    {
        var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
        actions.Children.Add(MaskIcon("Deshacer", "Undo", "DevelopSelectionUndo", "\uE7A7", UndoMaskSelection));
        actions.Children.Add(MaskIcon("Detectar de nuevo", "Detect again", "DevelopSelectionDetect", "\uE72C", async () =>
        {
            if (_maskModel is { IsEditingLightPollutionMask: true }) { await _maskModel.ReviewLightPollutionAsync(_maskModel.IsTimelapse, true); }
            else if (_maskModel is { IsEditingStackingMask: true }) { await _maskModel.BeginStackingSelectionAsync(true); }
            else if (_maskModel is not null) { await _maskModel.BeginDevelopSelectionAsync(true); }
        }));
        actions.Children.Add(MaskIcon("Invertir", "Invert", "DevelopSelectionInvert", "\uE8AB", () => ModifyMask(mask => mask.Inverted = !mask.Inverted)));
        actions.Children.Add(MaskIcon("Vaciar", "Clear", "DevelopSelectionClear", "\uE74D", () => ModifyMask(mask =>
        {
            mask.Polygon.Clear(); mask.Strokes.Clear(); mask.Inverted = EditingGroundMask; _newPolygon = true;
        })));
        return actions;
    }
    private StackPanel BuildMaskScope()
    {
        var scope = new StackPanel { Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center };
        var all = MaskScopeCheck("Todas las fotos", "All photos", "DevelopSelectionAll", "ApplyDevelopMaskToAll");
        all.ToolTip = MaskText("Si no se marca, la selección se guarda solo en esta foto.", "When unchecked, the selection is saved only for this photo.");
        scope.Children.Add(all);
        var separate = MaskScopeCheck("Detectar por foto", "Detect per photo", "DevelopSelectionPerPhoto", "DetectDevelopMaskPerPhoto");
        separate.Margin = new Thickness(0, 2, 0, 0);
        separate.ToolTip = MaskText("Al aplicar a todas, detecta cada foto por separado. Los retoques de esta foto no se copian.", "When applying to all, detect each photo separately. This photo's edits are not copied.");
        separate.SetBinding(IsEnabledProperty, new Binding("IsChecked") { Source = all });
        scope.Children.Add(separate);
        return scope;
    }

    private static CheckBox MaskScopeCheck(string es, string en, string id, string property)
    {
        var check = new CheckBox { Content = new TextBlock { Text = MaskText(es, en), TextWrapping = TextWrapping.Wrap, FontSize = 11 }, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAutomationId(check, id);
        check.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new Binding(property) { Mode = BindingMode.TwoWay });
        return check;
    }

    internal bool CanUndoMaskSelection => MaskEditing && !_committingMask && _maskUndo.Count > 0;

    internal void UndoMaskSelection()
    {
        if (_committingMask) { return; }
        EndMaskStroke();
        if (!_maskUndo.TryPop(out var previous) || _maskModel?.EditingDevelopMask is not { } mask) { return; }
        mask.Polygon = previous.Polygon; mask.Strokes = previous.Strokes; mask.Inverted = previous.Inverted; mask.Feather = previous.Feather;
        _updatingMaskTools = true; _maskFeather.Value = mask.Feather; _updatingMaskTools = false;
        RedrawMask();
    }

    private async void CommitMaskSelection()
    {
        if (_committingMask || _maskModel is null) { return; }
        _committingMask = true;
        _maskTools.IsEnabled = false;
        try { EndMaskStroke(); await _maskModel.AcceptDevelopSelectionAsync(); }
        finally { _committingMask = false; _maskTools.IsEnabled = true; }
    }
}