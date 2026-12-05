using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.App.Controls;

public sealed class RgbHistogram : Grid
{
    public static readonly DependencyProperty ClippingModeProperty = DependencyProperty.Register(nameof(ClippingMode), typeof(ClippingPreviewMode), typeof(RgbHistogram), new FrameworkPropertyMetadata(ClippingPreviewMode.None, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.BindsTwoWayByDefault));
    public ClippingPreviewMode ClippingMode { get => (ClippingPreviewMode)GetValue(ClippingModeProperty); set => SetValue(ClippingModeProperty, value); }
    public static readonly DependencyProperty ImageProperty = DependencyProperty.Register(nameof(Image), typeof(BitmapSource), typeof(RgbHistogram), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, ImageChanged));
    public BitmapSource? Image { get => (BitmapSource?)GetValue(ImageProperty); set => SetValue(ImageProperty, value); }
    private readonly int[,] _bins = new int[3, 256];
    public int SampleCount { get; private set; }
    public int Count(int channel, int bin) => _bins[channel, bin];
    public RgbHistogram()
    {
        Height = 132;
        MinWidth = 100;
        SetResourceReference(BackgroundProperty, "HistogramBackgroundBrush");
        AddClippingButton(ClippingPreviewMode.Shadows, HorizontalAlignment.Left, "HistogramShadowClipping", "HistogramShadowClippingHelp");
        AddClippingButton(ClippingPreviewMode.Highlights, HorizontalAlignment.Right, "HistogramHighlightClipping", "HistogramHighlightClippingHelp");
        Unloaded += (_, _) => SetCurrentValue(ClippingModeProperty, ClippingPreviewMode.None);
    }

    private void AddClippingButton(ClippingPreviewMode mode, HorizontalAlignment alignment, string id, string resource)
    {
        var button = new ClippingButton(pressed => SetCurrentValue(ClippingModeProperty, pressed ? mode : ClippingPreviewMode.None))
        {
            Width = 20, Height = 18, HorizontalAlignment = alignment, VerticalAlignment = VerticalAlignment.Top,
            Cursor = System.Windows.Input.Cursors.Hand, IsEnabled = Image is not null
        };
        var border = new FrameworkElementFactory(typeof(Border));
        border.SetValue(Border.BackgroundProperty, Brushes.Transparent);
        button.Template = new ControlTemplate(typeof(Button)) { VisualTree = border };
        AutomationProperties.SetAutomationId(button, id);
        button.SetResourceReference(AutomationProperties.NameProperty, resource);
        button.SetResourceReference(ToolTipProperty, resource);
        Children.Add(button);
    }

    private sealed class ClippingButton(Action<bool> changed) : Button
    {
        protected override void OnPropertyChanged(DependencyPropertyChangedEventArgs e)
        {
            base.OnPropertyChanged(e);
            if (e.Property == IsPressedProperty) { changed?.Invoke(IsPressed); }
        }
    }

    private static void ImageChanged(DependencyObject sender, DependencyPropertyChangedEventArgs e)
    {
        var histogram = (RgbHistogram)sender;
        histogram.UpdateBins((BitmapSource?)e.NewValue);
    }

    private void UpdateBins(BitmapSource? source)
    {
        Array.Clear(_bins);
        SampleCount = 0;
        foreach (var button in Children.OfType<Button>()) { button.IsEnabled = source is not null; }
        if (source is null) { return; }
        double scale = Math.Min(1, 800d / Math.Max(source.PixelWidth, source.PixelHeight));
        BitmapSource resized = scale < 1 ? new TransformedBitmap(source, new ScaleTransform(scale, scale)) : source;
        resized = new FormatConvertedBitmap(resized, PixelFormats.Bgra32, null, 0);
        var pixels = new byte[resized.PixelWidth * resized.PixelHeight * 4];
        resized.CopyPixels(pixels, resized.PixelWidth * 4, 0);
        SampleCount = pixels.Length / 4;
        for (int p = 0; p < pixels.Length; p += 4)
        {
            _bins[0, pixels[p + 2]]++;
            _bins[1, pixels[p + 1]]++;
            _bins[2, pixels[p]]++;
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        base.OnRender(dc);
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) { return; }
        double maximum = 1;
        foreach (int count in _bins) { maximum = Math.Max(maximum, count); }
        for (int bin = 0; bin < 256; bin++)
        {
            DrawBin(dc, bin, maximum, w, h);
        }
        var pen = new Pen(new SolidColorBrush(Color.FromArgb(70, 180, 180, 180)), 1);
        for (int i = 1; i < 4; i++) { dc.DrawLine(pen, new Point(w * i / 4, 0), new Point(w * i / 4, h)); }
        DrawClipping(dc, 0, 0);
        DrawClipping(dc, 255, Math.Max(0, w - 10));
    }

    private void DrawBin(DrawingContext dc, int bin, double maximum, double w, double h)
    {
        double[] heights = [_bins[0, bin] / maximum * (h - 12), _bins[1, bin] / maximum * (h - 12), _bins[2, bin] / maximum * (h - 12)];
        double[] levels = [0, .. heights.Order()];
        for (int i = 1; i < levels.Length; i++)
        {
            double top = levels[i], bottom = levels[i - 1];
            if (top <= bottom) { continue; }
            var color = Color.FromRgb(heights[0] >= top ? (byte)220 : (byte)25, heights[1] >= top ? (byte)220 : (byte)25, heights[2] >= top ? (byte)245 : (byte)25);
            dc.DrawRectangle(new SolidColorBrush(color), null, new Rect(bin * w / 256, h - top, w / 256 + .5, top - bottom));
        }
    }

    private void DrawClipping(DrawingContext dc, int bin, double x)
    {
        byte r = _bins[0, bin] > 0 ? (byte)255 : (byte)50, g = _bins[1, bin] > 0 ? (byte)255 : (byte)50, b = _bins[2, bin] > 0 ? (byte)255 : (byte)50;
        bool active = bin == 0 ? ClippingMode == ClippingPreviewMode.Shadows : ClippingMode == ClippingPreviewMode.Highlights;
        dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(r, g, b)), new Pen(active ? Brushes.White : Brushes.Gray, active ? 2 : 1), new Rect(x, 1, 9, 7));
    }
}
