using StarTrailStudio.Imaging;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Processing;
public static class SkyMaskRasterizer
{
    public static float[] Rasterize(SkyMask mask, int width, int height, CancellationToken token = default)
    {
        var pixels = new float[checked(width * height)];
        RasterizePolygon(mask, width, height, token, pixels);
        foreach (var stroke in mask.Strokes)
        {
            token.ThrowIfCancellationRequested();
            for (int i = 0; i < stroke.Points.Count; i++)
            {
                var a = stroke.Points[Math.Max(0, i - 1)];
                var b = stroke.Points[i];
                PaintStrokeSegment(width, height, pixels, stroke, a, b);
            }
        }

        int r = Math.Clamp((int)Math.Round(mask.Feather * Math.Min(width, height)), 0, 100);
        if (r > 0)
        {
            var temp = new float[pixels.Length];
            SmoothRows(width, height, pixels, r, temp, token);
            SmoothColumns(width, height, pixels, r, temp, token);
        }

        if (mask.Inverted)
        {
            for (int i = 0; i < pixels.Length; i++)
            {
                pixels[i] = 1 - pixels[i];
            }
        }

        return pixels;
    }

    private static void SmoothColumns(int width, int height, float[] pixels, int r, float[] temp, CancellationToken token)
    {
        ImageParallel.ForColumns(width, height, (columnStart, columnEnd) =>
        {
            for (int x = columnStart; x < columnEnd; x++)
            {
                SmoothColumn(width, height, pixels, r, temp, x);
            }
        }, token);
    }

    private static void SmoothRows(int width, int height, float[] pixels, int r, float[] temp, CancellationToken token)
    {
        ImageParallel.ForRows(width, height, (rowStart, rowEnd) =>
        {
            for (int y = rowStart; y < rowEnd; y++)
            {
                SmoothRow(width, pixels, r, temp, y);
            }
        }, token);
    }

    private static void PaintStrokeSegment(int width, int height, float[] pixels, MaskStroke stroke, ImagePoint a, ImagePoint b)
    {
        double ax = a.X * width, ay = a.Y * height, bx = b.X * width, by = b.Y * height;
        double radius = stroke.Radius * Math.Min(width, height);
        for (int y = Math.Max(0, (int)(Math.Min(ay, by) - radius)); y < Math.Min(height, Math.Max(ay, by) + radius + 1); y++)
        {
            for (int x = Math.Max(0, (int)(Math.Min(ax, bx) - radius)); x < Math.Min(width, Math.Max(ax, bx) + radius + 1); x++)
            {
                double dx = bx - ax, dy = by - ay;
                double t = dx * dx + dy * dy > 0 ? Math.Clamp(((x - ax) * dx + (y - ay) * dy) / (dx * dx + dy * dy), 0, 1) : 0;
                if (Math.Pow(x - ax - t * dx, 2) + Math.Pow(y - ay - t * dy, 2) <= radius * radius)
                {
                    pixels[y * width + x] = stroke.Erase ? 0 : 1;
                }
            }
        }
    }

    private static void RasterizePolygon(SkyMask mask, int width, int height, CancellationToken token, float[] pixels)
    {
        if (mask.Polygon.Count >= 64 && mask.Polygon.All(p => double.IsFinite(p.X) && double.IsFinite(p.Y)))
        {
            SkyMaskScanlines.Fill(mask.Polygon, width, height, pixels, token);
            return;
        }
        ImageParallel.ForRows(width, height, (rowStart, rowEnd) =>
        {
            var crossings = new double[mask.Polygon.Count];
            for (int y = rowStart; y < rowEnd; y++)
            {
                token.ThrowIfCancellationRequested();
                int count = ScanlineCrossings(mask.Polygon, (y + .5) / height, crossings);
                Array.Sort(crossings, 0, count);
                for (int i = 0; i + 1 < count; i += 2)
                {
                    int left = Math.Clamp((int)Math.Ceiling(crossings[i] * width - .5), 0, width);
                    int right = Math.Clamp((int)Math.Ceiling(crossings[i + 1] * width - .5), 0, width);
                    Array.Fill(pixels, 1f, y * width + left, right - left);
                }
            }
        }, token);
    }

    private static int ScanlineCrossings(IReadOnlyList<ImagePoint> polygon, double y, double[] crossings)
    {
        int count = 0;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i];
            var b = polygon[j];
            if ((a.Y > y) != (b.Y > y)) { crossings[count++] = (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X; }
        }
        return count;
    }
    private static void SmoothRow(int width, float[] pixels, int r, float[] temp, int y)
    {
        double sum = 0;
        for (int x = -r; x < width; x++)
        {
            if (x + r < width)
            {
                sum += pixels[y * width + x + r];
            }

            if (x - r - 1 >= 0)
            {
                sum -= pixels[y * width + x - r - 1];
            }

            if (x >= 0)
            {
                temp[y * width + x] = (float)(sum / (Math.Min(width - 1, x + r) - Math.Max(0, x - r) + 1));
            }
        }
    }

    private static void SmoothColumn(int width, int height, float[] pixels, int r, float[] temp, int x)
    {
        double sum = 0;
        for (int y = -r; y < height; y++)
        {
            if (y + r < height)
            {
                sum += temp[(y + r) * width + x];
            }

            if (y - r - 1 >= 0)
            {
                sum -= temp[(y - r - 1) * width + x];
            }

            if (y >= 0)
            {
                pixels[y * width + x] = (float)(sum / (Math.Min(height - 1, y + r) - Math.Max(0, y - r) + 1));
            }
        }
    }
}
