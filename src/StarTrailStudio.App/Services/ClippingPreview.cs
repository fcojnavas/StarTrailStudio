using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StarTrailStudio.App.Services;

public enum ClippingPreviewMode { None, Shadows, Highlights }

public static class ClippingPreview
{
    public static BitmapSource? Create(BitmapSource? source, ClippingPreviewMode mode)
    {
        if (source is null || mode == ClippingPreviewMode.None) { return source; }
        BitmapSource bitmap = source.Format == PixelFormats.Bgra32 ? source : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        int stride = checked(bitmap.PixelWidth * 4);
        var pixels = new byte[checked(stride * bitmap.PixelHeight)];
        bitmap.CopyPixels(pixels, stride, 0);
        byte limit = mode == ClippingPreviewMode.Shadows ? (byte)0 : (byte)255;
        for (int p = 0; p < pixels.Length; p += 4)
        {
            if (!IsClipped(pixels, p, limit)) { continue; }
            pixels[p] = mode == ClippingPreviewMode.Shadows ? (byte)255 : (byte)0;
            pixels[p + 1] = 0;
            pixels[p + 2] = mode == ClippingPreviewMode.Highlights ? (byte)255 : (byte)0;
        }
        var result = BitmapSource.Create(bitmap.PixelWidth, bitmap.PixelHeight, source.DpiX, source.DpiY, PixelFormats.Bgra32, null, pixels, stride);
        result.Freeze();
        return result;
    }

    private static bool IsClipped(byte[] pixels, int p, byte limit) => pixels[p + 3] != 0 && (pixels[p] == limit || pixels[p + 1] == limit || pixels[p + 2] == limit);
}
