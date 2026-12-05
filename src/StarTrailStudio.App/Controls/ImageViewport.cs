using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.App.Controls;
/// <summary>Fit-to-window and manual zoom relative to native image pixels.</summary>
public sealed partial class ImageViewport : Grid
{
    private static readonly Cursor ZoomInCursor = LoadZoomInCursor();

    private static Cursor LoadZoomInCursor()
    {
        using var stream = Application.GetResourceStream(new Uri("/StarTrailStudio;component/Resources/Cursors/ZoomIn.cur", UriKind.Relative)).Stream;
        // Preserve the asset's pixel size instead of Windows' default cursor size.
        return new Cursor(stream, false);
    }

    public static readonly DependencyProperty SourceProperty = DependencyProperty.Register(nameof(Source), typeof(BitmapSource), typeof(ImageViewport), new PropertyMetadata(null, OnSourceChanged));
    public static readonly DependencyProperty ClippingModeProperty = DependencyProperty.Register(nameof(ClippingMode), typeof(ClippingPreviewMode), typeof(ImageViewport), new PropertyMetadata(ClippingPreviewMode.None, (d, _) => ((ImageViewport)d).UpdateClippingPreview()));
    public ClippingPreviewMode ClippingMode { get => (ClippingPreviewMode)GetValue(ClippingModeProperty); set => SetValue(ClippingModeProperty, value); }
    private void UpdateClippingPreview() => _image.Source = ClippingPreview.Create(Source, ClippingMode);
    public static readonly DependencyProperty IsActualSizeProperty = DependencyProperty.Register(nameof(IsActualSize), typeof(bool), typeof(ImageViewport), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.BindsTwoWayByDefault, OnZoomChanged));
    public static readonly DependencyProperty NativePixelWidthProperty = DependencyProperty.Register(nameof(NativePixelWidth), typeof(int), typeof(ImageViewport), new PropertyMetadata(0, (d, _) => ((ImageViewport)d).ResizeImage()));
    private static readonly DependencyPropertyKey ZoomPercentagePropertyKey = DependencyProperty.RegisterReadOnly(nameof(ZoomPercentage), typeof(double), typeof(ImageViewport), new PropertyMetadata(0d));
    public static readonly DependencyProperty ZoomPercentageProperty = ZoomPercentagePropertyKey.DependencyProperty;
    public double ZoomPercentage => (double)GetValue(ZoomPercentageProperty);
    public int NativePixelWidth { get => (int)GetValue(NativePixelWidthProperty); set => SetValue(NativePixelWidthProperty, value); }

    private readonly Image _image = new()
    {
        Stretch = Stretch.Fill,
        Cursor = Cursors.Arrow
    };
    private readonly ScrollViewer _scroll = new()
    {
        HorizontalContentAlignment = HorizontalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        CanContentScroll = false,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        VerticalScrollBarVisibility = ScrollBarVisibility.Disabled
    };
    private Point _focus = new(.5, .5);
    private Point? _panStart;
    private Point _panOffset;
    private bool _zoomOnRelease;
    private bool _justZoomedIn;
    private double _zoomFactor = 1;
    private bool IsAtActualScale => Math.Abs(ZoomPercentage - 100) < .0001;

    private void UpdateImageCursor()
    {
        Cursor cursor = IsAtActualScale ? Cursors.Hand : ZoomInCursor;
        if (Source is null) { cursor = Cursors.Arrow; }
        if (MaskEditing) { cursor = MaskCursor; }
        _image.Cursor = cursor;
    }

    public void ZoomIn() => ChangeZoom(1.25);
    public void ZoomOut() => ChangeZoom(1 / 1.25);
    public void ShowActualSize()
    {
        if (Source is null || !IsEnabled)
        {
            return;
        }

        EndPan();
        _zoomFactor = 1;
        _justZoomedIn = false;
        SetCurrentValue(IsActualSizeProperty, true);
        ResizeImage();
    }

    public void FitToWindow()
    {
        EndPan();
        _zoomFactor = 1;
        _justZoomedIn = false;
        SetCurrentValue(IsActualSizeProperty, false);
        ResizeImage();
    }

    private void ChangeZoom(double multiplier)
    {
        if (Source is null || !IsEnabled)
        {
            return;
        }

        _zoomFactor = Math.Clamp(ZoomPercentage / 100 * multiplier, .01, 8);
        EndPan();
        _justZoomedIn = false;
        SetCurrentValue(IsActualSizeProperty, true);
        ResizeImage();
    }

    public ImageViewport()
    {
        ClipToBounds = true;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        Focusable = true;
        ToolTipService.SetIsEnabled(this, false);
        RenderOptions.SetBitmapScalingMode(_image, BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetAutomationId(_image, "ViewportImage");
        _scroll.Content = _image;
        Children.Add(_scroll);
        InitializeMaskEditor();
        _image.MouseLeftButtonDown += OnImagePointerDown;
        _image.MouseMove += OnImagePointerMove;
        _image.MouseLeftButtonUp += OnImagePointerUp;
        _image.LostMouseCapture += (_, _) => _panStart = null;
        KeyDown += OnZoomKeyDown;
        SizeChanged += (_, _) => ResizeImage();
        _scroll.ScrollChanged += OnViewportScrolled;
        ToolTipService.SetIsEnabled(_image, false);
    }

    public BitmapSource? Source { get => (BitmapSource?)GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public bool IsActualSize { get => (bool)GetValue(IsActualSizeProperty); set => SetValue(IsActualSizeProperty, value); }

    /// <param name = "position">Clicked position normalized to the displayed image.</param>
    public void ToggleZoom(Point position)
    {
        if (Source is null)
        {
            return;
        }

        _focus = new Point(Math.Clamp(position.X, 0, 1), Math.Clamp(position.Y, 0, 1));
        _zoomFactor = 1;
        SetCurrentValue(IsActualSizeProperty, !IsActualSize);
    }

    public void BeginPan(Point viewportPosition)
    {
        if (!IsAtActualScale || Source is null)
        {
            return;
        }

        _panStart = viewportPosition;
        _panOffset = new Point(_scroll.HorizontalOffset, _scroll.VerticalOffset);
    }

    public void PanTo(Point viewportPosition)
    {
        if (_panStart is not { } start)
        {
            return;
        }

        _scroll.ScrollToHorizontalOffset(_panOffset.X + start.X - viewportPosition.X);
        _scroll.ScrollToVerticalOffset(_panOffset.Y + start.Y - viewportPosition.Y);
    }

    public void EndPan()
    {
        _panStart = null;
        if (_image.IsMouseCaptured)
        {
            _image.ReleaseMouseCapture();
        }
    }

    protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
    {
        base.OnDpiChanged(oldDpi, newDpi);
        ResizeImage();
    }

    private static void OnSourceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var viewer = (ImageViewport)d;
        viewer.EndPan();
        viewer.UpdateClippingPreview();
        if (e.NewValue is null)
        {
            viewer._zoomFactor = 1;
            viewer._focus = new Point(.5, .5);
            viewer.SetCurrentValue(IsActualSizeProperty, false);
        }

        viewer.ResizeImage();
    }

    private static void OnZoomChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        var viewer = (ImageViewport)d;
        viewer.EndPan();
        RenderOptions.SetBitmapScalingMode(viewer._image, viewer.IsActualSize ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        viewer.ResizeImage();
    }

    private void ResizeImage()
    {
        Point focus = _focus;
        _scroll.HorizontalScrollBarVisibility = IsActualSize ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        _scroll.VerticalScrollBarVisibility = IsActualSize ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
        if (Source is not { } source)
        {
            SetValue(ZoomPercentagePropertyKey, 0d);
            UpdateImageCursor();
            return;
        }

        DpiScale dpi = VisualTreeHelper.GetDpi(this);
        double width = source.PixelWidth / dpi.DpiScaleX, height = source.PixelHeight / dpi.DpiScaleY;
        double nativeScale = NativePixelWidth > 0 ? NativePixelWidth / (double)source.PixelWidth : 1;
        double scale = IsActualSize ? nativeScale * _zoomFactor : Math.Min(nativeScale, Math.Min(ActualWidth / width, _scroll.ActualHeight / height));
        RenderOptions.SetBitmapScalingMode(_image, IsActualSize && _zoomFactor >= 1 ? BitmapScalingMode.NearestNeighbor : BitmapScalingMode.HighQuality);
        _image.Width = Math.Max(0, width * scale);
        _image.Height = Math.Max(0, height * scale);
        int originalWidth = NativePixelWidth > 0 ? NativePixelWidth : source.PixelWidth;
        SetValue(ZoomPercentagePropertyKey, IsActualSize ? _zoomFactor * 100 : Math.Min(100, _image.Width * dpi.DpiScaleX * 100 / originalWidth));
        UpdateImageCursor();
        RestoreFocus(focus);
        PositionMaskOverlay();
    }

    private void OnImagePointerDown(object sender, MouseButtonEventArgs e)
    {
        if (MaskEditing) { MaskPointerDown(e); return; }
        if (Source is null)
        {
            return;
        }

        Focus();
        if (IsAtActualScale && IsActualSize && e.ClickCount == 2)
        {
            EndPan();
            _zoomOnRelease = false;
            if (!_justZoomedIn)
            {
                ToggleZoom(new Point(.5, .5));
            }

            _justZoomedIn = false;
        }
        else if (IsAtActualScale)
        {
            _justZoomedIn = false;
            BeginPan(e.GetPosition(_scroll));
            _image.CaptureMouse();
        }
        else
        {
            _zoomOnRelease = true;
        }

        e.Handled = true;
    }

    private void OnImagePointerMove(object sender, MouseEventArgs e)
    {
        if (MaskEditing) { MaskPointerMove(e); return; }
        if (_panStart is not null && e.LeftButton == MouseButtonState.Pressed)
        {
            PanTo(e.GetPosition(_scroll));
            e.Handled = true;
        }
    }

    private void OnImagePointerUp(object sender, MouseButtonEventArgs e)
    {
        if (MaskEditing) { EndMaskStroke(); e.Handled = true; return; }
        bool zoom = _zoomOnRelease;
        _zoomOnRelease = false;
        EndPan();
        if (zoom && Source is not null && !IsAtActualScale)
        {
            Point p = e.GetPosition(_image);
            _focus = new Point(Math.Clamp(p.X / Math.Max(1, _image.ActualWidth), 0, 1), Math.Clamp(p.Y / Math.Max(1, _image.ActualHeight), 0, 1));
            ShowActualSize();
            _justZoomedIn = true;
        }

        e.Handled = true;
    }

    private void OnZoomKeyDown(object sender, KeyEventArgs e)
    {
        if (!MaskEditing && e.Key is Key.Enter or Key.Space && Source is not null)
        {
            ToggleZoom(new Point(.5, .5));
            e.Handled = true;
        }
    }

    private void OnViewportScrolled(object sender, ScrollChangedEventArgs e)
    {
        PositionMaskOverlay();
        if (IsActualSize && _image.Width > 0 && _image.Height > 0)
        {
            _focus = new Point(_scroll.ScrollableWidth > 0 ? (_scroll.HorizontalOffset + _scroll.ViewportWidth / 2) / _image.Width : .5, _scroll.ScrollableHeight > 0 ? (_scroll.VerticalOffset + _scroll.ViewportHeight / 2) / _image.Height : .5);
        }
    }

    private void RestoreFocus(Point focus)
    {
        _scroll.UpdateLayout();
        _scroll.ScrollToHorizontalOffset(IsActualSize ? focus.X * _image.Width - _scroll.ViewportWidth / 2 : 0);
        _scroll.ScrollToVerticalOffset(IsActualSize ? focus.Y * _image.Height - _scroll.ViewportHeight / 2 : 0);
        _focus = focus;
    }
}
