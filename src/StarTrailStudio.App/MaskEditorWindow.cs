using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App;

public sealed class MaskEditorWindow : Window
{
    private readonly Canvas _canvas = new();
    private readonly Image _overlay = new();
    private SkyMask _mask;
    private sealed record EditorState(SkyMask Mask, ImageRegion Region);
    private readonly List<string> _undoHistory = [];
    private Slider? _feather;
    private bool _restoringUndo;
    private readonly ComboBox _mode = new();
    private readonly Slider _radius = new()
    {
        Minimum = .002,
        Maximum = .1,
        Value = .02,
        Width = 100
    };
    private readonly bool _regionMode;
    private readonly Rectangle _rectangle = new()
    {
        Stroke = Brushes.Orange,
        StrokeThickness = 2,
        Fill = new SolidColorBrush(Color.FromArgb(45, 255, 160, 0))
    };
    private ImagePoint? _start;
    private List<ImagePoint>? _stroke;
    public SkyMask Result => _mask;
    public ImageRegion Region { get; private set; }

    private static string T(string es, string en) => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? es : en;
    public MaskEditorWindow(BitmapSource image, SkyMask mask, ImageRegion? region = null)
    {
        _mask = JsonSerializer.Deserialize<SkyMask>(JsonSerializer.Serialize(mask))!;
        _regionMode = region is not null;
        Region = region is null ? new() : JsonSerializer.Deserialize<ImageRegion>(JsonSerializer.Serialize(region))!;
        Title = _regionMode ? T("Seleccionar región", "Select region") : T("Máscara de cielo", "Sky mask");
        Width = 1100;
        Height = 800;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "PanelBackgroundBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        var root = new DockPanel
        {
            Margin = new Thickness(12)
        };
        Content = root;
        CommandBindings.Add(new CommandBinding(ApplicationCommands.Undo, (_, e) => { Undo(); e.Handled = true; }, (_, e) => { e.CanExecute = _undoHistory.Count > 0; e.Handled = true; }));
        InputBindings.Add(new KeyBinding(ApplicationCommands.Undo, Key.Z, ModifierKeys.Control));
        root.Children.Add(CreateEditMenu());
        var tools = new WrapPanel
        {
            Margin = new Thickness(0, 0, 0, 12)
        };
        DockPanel.SetDock(tools, Dock.Top);
        root.Children.Add(tools);
        void Button(string text, Action action)
        {
            var b = new Button
            {
                Content = text,
                Margin = new Thickness(4),
                Padding = new Thickness(10, 5, 10, 5)
            };
            b.Click += (_, _) => action();
            tools.Children.Add(b);
        }

        BuildMaskTools(Button, tools);
        Button(T("Aceptar", "Apply"), () =>
        {
            DialogResult = true;
        });
        Button(T("Cancelar", "Cancel"), () =>
        {
            DialogResult = false;
        });
        var help = new TextBlock
        {
            Text = _regionMode ? T("Arrastra para definir la región.", "Drag to define the region.") : T("Haz clic para dibujar el polígono del cielo. Usa el pincel para retocar. El color marca el cielo.", "Click to draw the sky polygon. Use the brush to refine it. Color marks the sky."),
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(4)
        };
        DockPanel.SetDock(help, Dock.Bottom);
        root.Children.Add(help);
        if (!_regionMode) { help.SetResourceReference(TextBlock.TextProperty, "MaskEditorHelp"); }
        System.Windows.Automation.AutomationProperties.SetAutomationId(help, "MaskEditorHelp");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_canvas, "MaskEditorCanvas");
        System.Windows.Automation.AutomationProperties.SetAutomationId(_overlay, "MaskEditorOverlay");
        _canvas.Width = 1000;
        _canvas.Height = 1000d * image.PixelHeight / image.PixelWidth;
        _canvas.Background = Brushes.Black;
        _canvas.Children.Add(new Image { Source = image, Width = _canvas.Width, Height = _canvas.Height });
        _overlay.Width = _canvas.Width;
        _overlay.Height = _canvas.Height;
        _overlay.IsHitTestVisible = false;
        RenderOptions.SetBitmapScalingMode(_overlay, BitmapScalingMode.HighQuality);
        _canvas.Children.Add(_overlay);
        _canvas.Children.Add(_rectangle);
        root.Children.Add(new Viewbox { Child = _canvas, Stretch = Stretch.Uniform });
        _canvas.MouseLeftButtonDown += Down;
        _canvas.MouseMove += Move;
        _canvas.MouseLeftButtonUp += Up;
        Redraw();
    }

    private static Menu CreateEditMenu()
    {
        var menu = new Menu();
        menu.SetResourceReference(BackgroundProperty, "PanelBackgroundBrush");
        menu.SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        System.Windows.Automation.AutomationProperties.SetAutomationId(menu, "MaskEditorMenu");
        var editMenu = new MenuItem();
        editMenu.SetResourceReference(HeaderedItemsControl.HeaderProperty, "MenuEdit");
        var undoItem = new MenuItem { Command = ApplicationCommands.Undo, InputGestureText = "Ctrl+Z" };
        undoItem.SetResourceReference(HeaderedItemsControl.HeaderProperty, "Undo");
        System.Windows.Automation.AutomationProperties.SetAutomationId(undoItem, "MaskUndoMenuItem");
        editMenu.Items.Add(undoItem);
        menu.Items.Add(editMenu);
        DockPanel.SetDock(menu, Dock.Top);
        return menu;
    }

    private ImagePoint Point(MouseEventArgs e)
    {
        var p = e.GetPosition(_canvas);
        return new(Math.Clamp(p.X / _canvas.Width, 0, 1), Math.Clamp(p.Y / _canvas.Height, 0, 1));
    }

    private void Down(object sender, MouseButtonEventArgs e)
    {
        var p = Point(e);
        Remember();
        _canvas.CaptureMouse();
        if (_regionMode)
        {
            _start = p;
        }
        else if (_mode.SelectedIndex == 0)
        {
            _mask.Polygon.Add(p);
            Redraw();
        }
        else
        {
            _stroke = [p];
            _mask.Strokes.Add(new(_stroke, _radius.Value, _mode.SelectedIndex == 2));
            Redraw();
        }
    }

    private void Move(object sender, MouseEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed)
        {
            return;
        }

        var p = Point(e);
        if (_regionMode && _start is { } a)
        {
            if (Math.Abs(a.X - p.X) < .002 || Math.Abs(a.Y - p.Y) < .002)
            {
                return;
            }

            Region = new()
            {
                X = Math.Min(a.X, p.X),
                Y = Math.Min(a.Y, p.Y),
                Width = Math.Abs(a.X - p.X),
                Height = Math.Abs(a.Y - p.Y)
            };
            Redraw();
        }
        else if (_stroke is not null)
        {
            _stroke.Add(p);
            Redraw();
        }
    }

    private void Up(object sender, MouseButtonEventArgs e)
    {
        _stroke = null;
        _start = null;
        _canvas.ReleaseMouseCapture();
    }

    private void Remember()
    {
        _undoHistory.Add(JsonSerializer.Serialize(new EditorState(_mask, Region)));
        if (_undoHistory.Count > 50) { _undoHistory.RemoveAt(0); }
    }

    private void Undo()
    {
        if (_undoHistory.Count == 0) { return; }
        _stroke = null;
        _start = null;
        _canvas.ReleaseMouseCapture();
        var previous = JsonSerializer.Deserialize<EditorState>(_undoHistory[^1])!;
        _undoHistory.RemoveAt(_undoHistory.Count - 1);
        _mask = previous.Mask;
        Region = previous.Region;
        _restoringUndo = true;
        try { if (_feather is not null) { _feather.Value = _mask.Feather; } }
        finally { _restoringUndo = false; }
        Redraw();
    }

    private void Redraw()
    {
        if (_regionMode)
        {
            _rectangle.Width = Region.Width * _canvas.Width;
            _rectangle.Height = Region.Height * _canvas.Height;
            Canvas.SetLeft(_rectangle, Region.X * _canvas.Width);
            Canvas.SetTop(_rectangle, Region.Y * _canvas.Height);
            return;
        }

        _rectangle.Visibility = Visibility.Collapsed;
        // Supersample the display overlay so its one-pixel contour stays fine on high-DPI screens.
        // This does not change the mask used for image processing.
        int w = 2000, h = Math.Max(1, (int)(_canvas.Height * 2));
        var mask = SkyMaskRasterizer.Rasterize(_mask, w, h);
        var bytes = new byte[w * h * 4];
        for (int i = 0; i < mask.Length; i++)
        {
            bytes[i * 4] = 220;
            bytes[i * 4 + 1] = 170;
            bytes[i * 4 + 3] = (byte)(mask[i] * 130);
            if (mask[i] >= .5f && IsMaskBoundary(mask, i, w, h))
            {
                bytes[i * 4] = 255;
                bytes[i * 4 + 1] = 255;
                bytes[i * 4 + 3] = 210;
            }
        }

        _overlay.Source = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, bytes, w * 4);
        foreach (var shape in _canvas.Children.OfType<Polyline>().ToArray())
        {
            _canvas.Children.Remove(shape);
        }

        // Completed contours come from mask coverage, including holes and brush edits.
        // Automatic polygons contain doubled bridges which must never be stroked.
        if (_mask.Polygon.Count is > 0 and < 3)
        {
            _canvas.Children.Add(new Polyline { Stroke = Brushes.Cyan, StrokeThickness = 2, IsHitTestVisible = false, Points = new PointCollection(_mask.Polygon.Select(p => new Point(p.X * _canvas.Width, p.Y * _canvas.Height))) });
        }
    }

    private static bool IsMaskBoundary(float[] mask, int p, int width, int height)
    {
        int x = p % width, y = p / width;
        return (x > 0 && mask[p - 1] < .5f) || (x + 1 < width && mask[p + 1] < .5f)
            || (y > 0 && mask[p - width] < .5f) || (y + 1 < height && mask[p + width] < .5f);
    }

    private void BuildMaskTools(Action<string, Action> Button, WrapPanel tools)
    {
        if (!_regionMode)
        {
            _mode.ItemsSource = new[]
            {
                T("Polígono", "Polygon"),
                T("Pincel añadir", "Add brush"),
                T("Pincel borrar", "Erase brush")
            };
            _mode.SelectedIndex = _mask.IsDefined ? 1 : 0;
            System.Windows.Automation.AutomationProperties.SetAutomationId(_mode, "MaskEditorTool");
            _mode.SetResourceReference(StyleProperty, "CandidateComboBox");
            var modeRow = Controls.CompactSelectionRow.Create(T("Herramienta", "Tool"), _mode);
            modeRow.Width = 265;
            tools.Children.Add(modeRow);
            Controls.SliderReset.SetDefaultValue(_radius, .02);
            System.Windows.Automation.AutomationProperties.SetAutomationId(_radius, "MaskBrushRadius");
            var radiusRow = Controls.CompactSliderRow.Create(T("Radio del pincel", "Brush radius"), _radius, "0.###");
            radiusRow.Width = 265;
            tools.Children.Add(radiusRow);
            Button(T("Deshacer", "Undo"), Undo);
            Button(T("Invertir", "Invert"), () =>
            {
                Remember();
                _mask.Inverted = !_mask.Inverted;
                Redraw();
            });
            Button(T("Vaciar", "Clear"), () =>
            {
                Remember();
                _mask.Polygon.Clear();
                _mask.Strokes.Clear();
                _mask.Inverted = false;
                Redraw();
            });
            var feather = new Slider
            {
                Minimum = 0,
                Maximum = Math.Max(.03, _mask.Feather),
                Value = _mask.Feather,
                Width = 100
            };
            Controls.SliderReset.SetDefaultValue(feather, new SkyMask().Feather);
            System.Windows.Automation.AutomationProperties.SetAutomationId(feather, "MaskFeather");
            _feather = feather;
            feather.ValueChanged += (_, _) =>
            {
                if (!_restoringUndo) { Remember(); }
                _mask.Feather = feather.Value;
                Redraw();
            };
            var featherRow = Controls.CompactSliderRow.Create(T("Suavizado", "Feather"), feather, "0.###");
            featherRow.Width = 265;
            tools.Children.Add(featherRow);
        }
    }
}
