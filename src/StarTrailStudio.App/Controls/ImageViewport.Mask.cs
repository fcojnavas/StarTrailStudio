using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Controls;

public sealed partial class ImageViewport
{
    private readonly Canvas _maskCanvas = new() { IsHitTestVisible = false, ClipToBounds = true };
    private readonly Image _maskOverlay = new() { Stretch = Stretch.Fill };
    private readonly Ellipse _brushCircle = new() { Stroke = Brushes.White, StrokeThickness = 2, Visibility = Visibility.Collapsed };
    private readonly WrapPanel _maskTools = new() { Visibility = Visibility.Collapsed, VerticalAlignment = VerticalAlignment.Center };
    private readonly ComboBox _maskMode = new() { Width = 150, SelectedIndex = 1 };
    private readonly Slider _maskRadius = new() { Minimum = .002, Maximum = .1, Value = .02, Width = 110 };
    private readonly Slider _maskFeather = new() { Minimum = 0, Maximum = .1, Width = 110 };
    private readonly Stack<SkyMask> _maskUndo = new();
    private readonly DispatcherTimer _maskRedrawTimer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private MainWindowViewModel? _maskModel;
    private SkyMask? _displayedMask;
    private List<ImagePoint>? _maskStroke;
    private bool _newPolygon = true;
    private bool _updatingMaskTools;
    private bool _committingMask;
    private Cursor MaskCursor => _maskMode.SelectedIndex == 0 ? Cursors.Cross : Cursors.None;
    private bool MaskEditing => _maskModel?.EditingDevelopMask is not null && (!_maskModel.IsTimelapse || _maskModel.IsEditingLightPollutionMask);
    private bool EditingGroundMask => _maskModel is { IsEditingLightPollutionMask: false, IsEditingStackingMask: false, DevelopTarget: DevelopTarget.Ground };
    private static string MaskText(string es, string en) => System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? es : en;

    public void AttachSelectionToolbar(Panel host)
    {
        host.Children.Add(_maskTools);
    }

    private void InitializeMaskEditor()
    {
        AutomationProperties.SetAutomationId(_maskOverlay, "DevelopSelectionOverlay");
        Children.Add(_maskCanvas);
        _maskCanvas.Children.Add(_maskOverlay);
        _maskCanvas.Children.Add(_brushCircle);
        AutomationProperties.SetAutomationId(_maskTools, "DevelopSelectionTools");
        AutomationProperties.SetAutomationId(_maskMode, "DevelopSelectionTool");
        SliderReset.SetDefaultValue(_maskRadius, .02);
        AutomationProperties.SetAutomationId(_maskRadius, "DevelopBrushRadius");
        AutomationProperties.SetAutomationId(_maskFeather, "DevelopSelectionFeather");
        _maskMode.SelectionChanged += (_, _) =>
        {
            _newPolygon = true;
            _brushCircle.Visibility = Visibility.Collapsed;
            _maskRadius.IsEnabled = _maskMode.SelectedIndex != 0;
            if (MaskEditing) { _image.Cursor = MaskCursor; }
        };
        _maskRadius.ValueChanged += (_, _) => UpdateBrushCircle(Mouse.GetPosition(_image));
        _maskFeather.ValueChanged += (_, _) =>
        {
            if (!_updatingMaskTools && _maskModel?.EditingDevelopMask is { } mask)
            {
                RememberMask();
                mask.Feather = _maskFeather.Value;
                QueueMaskRedraw();
            }
        };
        _image.MouseLeave += (_, _) => _brushCircle.Visibility = Visibility.Collapsed;
        _image.LostMouseCapture += (_, _) => _maskStroke = null;
        _image.SizeChanged += (_, _) => PositionMaskOverlay();
        _scroll.SizeChanged += (_, _) => ResizeImage();
        _maskRedrawTimer.Tick += (_, _) => { _maskRedrawTimer.Stop(); RedrawMask(); };
        DataContextChanged += (_, _) => AttachMaskModel();
        Loaded += (_, _) => AttachMaskModel();
        Unloaded += (_, _) =>
        {
            if (_maskModel is not null) { _maskModel.PropertyChanged -= MaskModelChanged; }
            _maskModel = null;
            _maskRedrawTimer.Stop();
        };
    }

    private void AttachMaskModel()
    {
        if (_maskModel is not null) { _maskModel.PropertyChanged -= MaskModelChanged; }
        _maskModel = DataContext as MainWindowViewModel;
        if (_maskModel is not null) { _maskModel.PropertyChanged += MaskModelChanged; }
        BuildMaskToolbar();
        UpdateMaskEditor();
    }

    private void MaskModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainWindowViewModel.IsBusy)) { _maskTools.IsEnabled = !_maskModel!.IsBusy && !_committingMask; }
        if (e.PropertyName == nameof(MainWindowViewModel.StudioLanguage)) { BuildMaskToolbar(); }
        if (e.PropertyName is nameof(MainWindowViewModel.EditingDevelopMask) or nameof(MainWindowViewModel.DevelopTarget) or nameof(MainWindowViewModel.IsTimelapse)) { UpdateMaskEditor(); }
    }

    private void UpdateMaskEditor()
    {
        EndMaskStroke();
        var mask = _maskModel?.EditingDevelopMask;
        BuildMaskToolbar();
        if (!ReferenceEquals(mask, _displayedMask))
        {
            SetDisplayedMask(mask);
            _updatingMaskTools = true;
            _maskFeather.Value = mask?.Feather ?? 0;
            _updatingMaskTools = false;
        }
        _maskTools.Visibility = MaskEditing ? Visibility.Visible : Visibility.Collapsed;
        _maskCanvas.Visibility = MaskEditing ? Visibility.Visible : Visibility.Collapsed;
        UpdateImageCursor();
        _zoomOnRelease = false;
        _brushCircle.Visibility = Visibility.Collapsed;
        RedrawMask();
        Dispatcher.BeginInvoke(ResizeImage, DispatcherPriority.Loaded);
    }

    private void SetDisplayedMask(SkyMask? mask)
    {
        if (mask is not null && _displayedMask is not null) { _maskUndo.Push(MainWindowViewModel.CopyDevelopMask(_displayedMask)); }
        else { _maskUndo.Clear(); }
        _newPolygon = true;
        _displayedMask = mask;
        if (_maskModel?.IsEditingStackingMask == true) { _maskMode.SelectedIndex = 1; }
    }

    private void RememberMask()
    {
        if (_maskModel?.EditingDevelopMask is { } mask) { _maskUndo.Push(MainWindowViewModel.CopyDevelopMask(mask)); }
    }
    private void ModifyMask(Action<SkyMask> action)
    {
        if (_maskModel?.EditingDevelopMask is not { } mask) { return; }
        EndMaskStroke(); RememberMask(); action(mask); RedrawMask();
    }
    private ImagePoint MaskPoint(MouseEventArgs e)
    {
        var p = e.GetPosition(_image);
        return new(Math.Clamp(p.X / Math.Max(1, _image.ActualWidth), 0, 1), Math.Clamp(p.Y / Math.Max(1, _image.ActualHeight), 0, 1));
    }
    private void MaskPointerDown(MouseButtonEventArgs e)
    {
        if (_committingMask || _maskModel?.EditingDevelopMask is not { } mask) { return; }
        RememberMask();
        var point = MaskPoint(e);
        if (_maskMode.SelectedIndex == 0)
        {
            if (_newPolygon)
            {
                mask.Polygon.Clear(); mask.Strokes.Clear(); mask.Inverted = EditingGroundMask;
                _newPolygon = false;
            }
            mask.Polygon.Add(point);
        }
        else
        {
            _maskStroke = [point];
            bool erase = (_maskMode.SelectedIndex == 2) ^ (EditingGroundMask) ^ mask.Inverted;
            mask.Strokes.Add(new(_maskStroke, _maskRadius.Value, erase));
            _image.CaptureMouse();
        }
        QueueMaskRedraw(); UpdateBrushCircle(e.GetPosition(_image)); e.Handled = true;
    }
    private void MaskPointerMove(MouseEventArgs e)
    {
        if (_maskStroke is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            _maskStroke.Add(MaskPoint(e)); QueueMaskRedraw();
        }
        UpdateBrushCircle(e.GetPosition(_image)); e.Handled = true;
    }
    private void EndMaskStroke()
    {
        _maskStroke = null;
        if (_image.IsMouseCaptured) { _image.ReleaseMouseCapture(); }
    }
    private void UpdateBrushCircle(Point p)
    {
        if (!MaskEditing || _maskMode.SelectedIndex == 0 || !_image.IsMouseOver) { _brushCircle.Visibility = Visibility.Collapsed; return; }
        var origin = _image.TranslatePoint(new Point(), _maskCanvas);
        double radius = _maskRadius.Value * Math.Min(_image.ActualWidth, _image.ActualHeight);
        _brushCircle.Width = _brushCircle.Height = radius * 2;
        Canvas.SetLeft(_brushCircle, origin.X + p.X - radius); Canvas.SetTop(_brushCircle, origin.Y + p.Y - radius);
        _brushCircle.Visibility = Visibility.Visible;
    }
    private void QueueMaskRedraw() { if (!_maskRedrawTimer.IsEnabled) { _maskRedrawTimer.Start(); } }
    private void RedrawMask()
    {
        if (!MaskEditing || Source is not { } source || _maskModel?.EditingDevelopMask is not { } mask) { _maskOverlay.Source = null; return; }
        double scale = Math.Min(1, 1600d / Math.Max(source.PixelWidth, source.PixelHeight));
        int width = Math.Max(1, (int)(source.PixelWidth * scale)), height = Math.Max(1, (int)(source.PixelHeight * scale));
        var coverage = SkyMaskRasterizer.Rasterize(mask, width, height);
        var pixels = new byte[width * height * 4];
        bool ground = EditingGroundMask;
        for (int i = 0; i < coverage.Length; i++)
        {
            pixels[i * 4] = 255; pixels[i * 4 + 1] = 175;
            pixels[i * 4 + 3] = (byte)(95 * (ground ? 1 - coverage[i] : coverage[i]));
        }
        RenderOptions.SetBitmapScalingMode(_maskOverlay, mask.Feather == 0 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        _maskOverlay.Source = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgra32, null, pixels, width * 4);
        PositionMaskOverlay();
    }
    private void PositionMaskOverlay()
    {
        if (!MaskEditing || _image.ActualWidth <= 0) { return; }
        var origin = _image.TranslatePoint(new Point(), _maskCanvas);
        _maskOverlay.Width = _image.ActualWidth; _maskOverlay.Height = _image.ActualHeight;
        Canvas.SetLeft(_maskOverlay, origin.X); Canvas.SetTop(_maskOverlay, origin.Y);
    }
}
