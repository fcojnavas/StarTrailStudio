using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;

namespace StarTrailStudio.App.Controls;

/// <summary>A slider with an editable value; the slider range expands for valid typed values.</summary>
public sealed class NumericSlider : UserControl
{
    public static readonly DependencyProperty ValueProperty = DependencyProperty.Register(nameof(Value), typeof(double), typeof(NumericSlider),
        new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnValueChanged));

    private readonly Slider _slider;
    private readonly TextBox _number;
    private readonly double _maximum, _increment;
    private bool _synchronizing;

    public double Value
    {
        get => (double)GetValue(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public void ShowTemperatureGradient()
    {
        _slider.Background = new LinearGradientBrush(Color.FromRgb(70, 140, 235), Color.FromRgb(245, 174, 65), 0);
        _slider.Foreground = Brushes.Transparent;
        _slider.BorderBrush = Brushes.Transparent;
        _number.Width = 52;
    }

    public void ShowTintGradient()
    {
        _slider.Background = new LinearGradientBrush(new GradientStopCollection
        {
            new(Color.FromRgb(80, 180, 110), 0),
            new(Color.FromRgb(150, 150, 150), .5),
            new(Color.FromRgb(200, 100, 200), 1)
        }, 0);
        _slider.Foreground = Brushes.Transparent;
        _slider.BorderBrush = Brushes.Transparent;
        AutomationProperties.SetAutomationId(_slider, "DevelopTintSlider");
    }
    public NumericSlider(string label, double minimum, double maximum, double increment, double limit = int.MaxValue, bool compact = false, string? automationId = null)
    {
        _maximum = maximum;
        _increment = increment;
        _slider = new Slider { Minimum = minimum, Maximum = maximum, SmallChange = increment, LargeChange = increment * 10, TickFrequency = increment, IsSnapToTickEnabled = true, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0) };
        _number = new TextBox { Width = 64, Padding = new Thickness(4), TextAlignment = TextAlignment.Right };
        if (automationId is not null) { AutomationProperties.SetAutomationId(_slider, automationId); }
        AutomationProperties.SetName(_slider, label);
        AutomationProperties.SetName(_number, label);
        _number.SetResourceReference(BackgroundProperty, "ControlBackgroundBrush");
        _number.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        _number.SetResourceReference(BorderBrushProperty, "BorderBrush");
        _number.SetResourceReference(TextBox.CaretBrushProperty, "PrimaryTextBrush");
        var binding = new Binding(nameof(Value)) { Source = this, Mode = BindingMode.TwoWay, UpdateSourceTrigger = UpdateSourceTrigger.LostFocus, ConverterCulture = CultureInfo.CurrentCulture, StringFormat = increment >= 1 ? "0" : "0.##" };
        binding.ValidationRules.Add(new NumericRange(minimum, limit, increment >= 1));
        _number.SetBinding(TextBox.TextProperty, binding);
        _number.KeyDown += OnNumberKeyDown;
        _slider.ValueChanged += OnSliderValueChanged;
        var row = new DockPanel();
        if (compact)
        {
            _number.Width = 46;
            _number.Padding = new Thickness(2, 1, 2, 1);
            _number.Height = 24;
            _number.VerticalContentAlignment = VerticalAlignment.Center;
            _slider.Margin = new Thickness(0, 0, 5, 0);
            row.Children.Add(new TextBlock { Text = label, ToolTip = label, TextTrimming = TextTrimming.CharacterEllipsis, Width = 108, FontSize = 11, VerticalAlignment = VerticalAlignment.Center });
        }
        DockPanel.SetDock(_number, Dock.Right);
        row.Children.Add(_number);
        row.Children.Add(_slider);
        Content = row;
    }

    private static void OnValueChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var control = (NumericSlider)sender;
        control._synchronizing = true;
        control._slider.Maximum = Math.Max(control._maximum, control.Value);
        control._slider.Value = control.Value;
        control._synchronizing = false;
    }

    private void OnSliderValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_synchronizing)
        {
            SetCurrentValue(ValueProperty, Math.Round(e.NewValue / _increment) * _increment);
            _number.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
        }
    }

    private void OnNumberKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _number.GetBindingExpression(TextBox.TextProperty)?.UpdateSource();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _number.GetBindingExpression(TextBox.TextProperty)?.UpdateTarget();
            e.Handled = true;
        }
    }

    private sealed class NumericRange(double minimum, double maximum, bool integer) : ValidationRule
    {
        public override ValidationResult Validate(object value, CultureInfo cultureInfo)
        {
            bool valid = double.TryParse(value?.ToString(), NumberStyles.Float, cultureInfo, out double number)
                && double.IsFinite(number) && number >= minimum && number <= maximum;
            if (integer && Math.Abs(number % 1) > 0)
            {
                valid = false;
            }
            return valid ? ValidationResult.ValidResult : new ValidationResult(false, $"{minimum} … {maximum}");
        }
    }
}
