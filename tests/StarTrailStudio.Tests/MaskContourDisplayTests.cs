using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Media;
using System.Windows.Shapes;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void CheckCompoundMaskContour()
    {
        var mask = new SkyMask
        {
            Feather = 0,
            Polygon = [new(0, 0), new(1, 0), new(1, .7), new(0, .7), new(0, 0),
                new(.4, .2), new(.6, .2), new(.6, .4), new(.4, .4), new(.4, .2), new(0, 0)]
        };
        // The doubled bridge crosses (.2, .1); it has zero area and is not a boundary.
        var before = SkyMaskRasterizer.Rasterize(mask, 500, 500);
        string original = JsonSerializer.Serialize(mask);
        var codec = new WpfImageCodec();
        var editor = new MaskEditorWindow(codec.ToBitmapSource(new PixelBuffer(2, 2, new byte[16])), mask);
        try
        {
            var canvas = (Canvas)((DockPanel)editor.Content).Children.OfType<Viewbox>().Single().Child;
            Assert(!canvas.Children.OfType<Polyline>().Any(), "An automatic bridge is still stroked as a polygon edge.");
            var overlay = canvas.Children.OfType<Image>().Single(i => AutomationProperties.GetAutomationId(i) == "MaskEditorOverlay");
            var bitmap = (BitmapSource)overlay.Source;
            Assert(bitmap.PixelWidth >= canvas.Width * 2 && RenderOptions.GetBitmapScalingMode(overlay) == BitmapScalingMode.HighQuality, "The display overlay is undersampled for a high-DPI window.");
            CheckMaskMenuTheme(editor);
            var bytes = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
            bitmap.CopyPixels(bytes, bitmap.PixelWidth * 4, 0);
            Assert(OverlayAlpha(bytes, bitmap.PixelWidth, .2, .1) == 130, "The doubled bridge is visible across the sky.");
            Assert(OverlayAlpha(bytes, bitmap.PixelWidth, .5, .3) == 0, "The foreground island is colored as sky.");
            Assert(OverlayAlpha(bytes, bitmap.PixelWidth, .5, .9) == 0, "The ground is colored as sky.");
            Assert(OverlayAlpha(bytes, bitmap.PixelWidth, .4 - 1d / bitmap.PixelWidth, .3) == 210, "The true island boundary is missing.");
            Assert(OverlayAlpha(bytes, bitmap.PixelWidth, .5, .7 - 1d / bitmap.PixelWidth) == 210, "The true horizon boundary is missing.");
            Assert(before.SequenceEqual(SkyMaskRasterizer.Rasterize(editor.Result, 500, 500)) && original == JsonSerializer.Serialize(mask), "Displaying the contour changed mask coverage or source data.");
        }
        finally { editor.Close(); }
    }

    private static void CheckMaskMenuTheme(MaskEditorWindow editor)
    {
        var menu = ((DockPanel)editor.Content).Children.OfType<Menu>().Single();
        var theme = new ResourceDictionary();
        editor.Resources.MergedDictionaries.Add(theme);
        try
        {
            foreach (string name in new[] { "Light", "Dark" })
            {
                theme.Source = new Uri($"pack://application:,,,/StarTrailStudio;component/Themes/{name}.xaml");
                var expectedBackground = (SolidColorBrush)editor.FindResource("PanelBackgroundBrush");
                var expectedForeground = (SolidColorBrush)editor.FindResource("PrimaryTextBrush");
                Assert(((SolidColorBrush)menu.Background).Color == expectedBackground.Color && ((SolidColorBrush)menu.Foreground).Color == expectedForeground.Color, "Mask menu does not follow the " + name + " theme.");
                Assert(expectedBackground.Color != expectedForeground.Color, "Mask menu has no text contrast.");
            }
        }
        finally { editor.Resources.MergedDictionaries.Remove(theme); }
    }

    private static int OverlayAlpha(byte[] pixels, int width, double x, double y) => pixels[((int)Math.Round(y * width) * width + (int)Math.Round(x * width)) * 4 + 3];
}
