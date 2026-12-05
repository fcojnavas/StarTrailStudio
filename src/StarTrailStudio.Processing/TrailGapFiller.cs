using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public static class TrailGapFiller
{
    // Follow locally measured tangents and require sustained ridges at both ends.
    // Detection only reads the source: bridges cannot grow into new bridges.
    public static PixelBuffer Fill(PixelBuffer source, int maxGap = 3, double strength = .85, CancellationToken token = default, Action<int, int, int, double>? bridgePixel = null)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maxGap);
        if (!double.IsFinite(strength) || strength < 0 || strength > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(strength));
        }

        token.ThrowIfCancellationRequested();
        if (strength == 0)
        {
            return source;
        }

        return new GapSearch(source, maxGap, strength, token, bridgePixel).Run();
    }

    private sealed class GapSearch(PixelBuffer source, int maxGap, double strength, CancellationToken token, Action<int, int, int, double>? bridgePixel)
    {
        private readonly int w = source.Width;
        private readonly int h = source.Height;
        private readonly byte[] gray = new byte[source.Width * source.Height];
        private readonly byte[] output = (byte[])source.Pixels.Clone();
        private readonly int support = Math.Clamp(maxGap / 2, 3, 7);
        private readonly int normal = Math.Clamp(maxGap / 3, 2, 6);
        public PixelBuffer Run()
        {
            for (int y = 0; y < h; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x, p = i * 4;
                    gray[i] = (byte)((source.Pixels[p] * 29 + source.Pixels[p + 1] * 150 + source.Pixels[p + 2] * 77) >> 8);
                }
            }

            int margin = Math.Max(5, normal + 1);
            for (int y = margin; y < h - margin; y++)
            {
                token.ThrowIfCancellationRequested();
                for (int x = margin; x < w - margin; x++)
                {
                    InspectEndpoint(y, x);
                }
            }

            return new PixelBuffer(w, h, output);
        }

        private bool Inside(double x, double y, int margin = 1) => x >= margin && y >= margin && x < w - margin - 1 && y < h - margin - 1;
        private double Sample(double x, double y)
        {
            int ix = (int)x, iy = (int)y;
            double fx = x - ix, fy = y - iy;
            int p = iy * w + ix;
            return (gray[p] * (1 - fx) + gray[p + 1] * fx) * (1 - fy) + (gray[p + w] * (1 - fx) + gray[p + w + 1] * fx) * fy;
        }

        private bool Tangent(int x, int y, out double dx, out double dy)
        {
            dx = dy = 0;
            if (!Inside(x, y, 5))
            {
                return false;
            }

            double xx = 0, xy = 0, yy = 0;
            for (int oy = -3; oy <= 3; oy++)
            {
                for (int ox = -3; ox <= 3; ox++)
                {
                    int p = (y + oy) * w + x + ox;
                    double gx = (3d * (gray[p - w + 1] - gray[p - w - 1] + gray[p + w + 1] - gray[p + w - 1]) + 10d * (gray[p + 1] - gray[p - 1])) / 16;
                    double gy = (3d * (gray[p + w - 1] - gray[p - w - 1] + gray[p + w + 1] - gray[p - w + 1]) + 10d * (gray[p + w] - gray[p - w])) / 16;
                    xx += gx * gx;
                    xy += gx * gy;
                    yy += gy * gy;
                }
            }

            double energy = xx + yy;
            if (energy < 200 || Math.Sqrt((xx - yy) * (xx - yy) + 4 * xy * xy) < energy * .45)
            {
                return false;
            }

            double angle = .5 * Math.Atan2(2 * xy, xx - yy) + Math.PI / 2;
            dx = Math.Cos(angle);
            dy = Math.Sin(angle);
            return true;
        }

        private double Contrast(double x, double y, double dx, double dy)
        {
            double nx = -dy * normal, ny = dx * normal;
            if (!Inside(x + nx, y + ny) || !Inside(x - nx, y - ny))
            {
                return 0;
            }

            return Sample(x, y) - Math.Max(Sample(x + nx, y + ny), Sample(x - nx, y - ny));
        }

        private bool Supported(double x, double y, double dx, double dy, double contrast)
        {
            for (int step = 1; step <= 3; step++)
            {
                double distance = support * step / 3d;
                double sx = x + dx * distance, sy = y + dy * distance;
                if (!Inside(sx, sy, normal + 1) || Contrast(sx, sy, dx, dy) < Math.Max(8, contrast * .3))
                {
                    return false;
                }
            }

            return true;
        }

        private void DrawBridge(int y, int x, int start, int distance, int ix, int iy, int end)
        {
            for (int k = 1; k < distance; k++)
            {
                double fraction = k / (double)distance;
                int px = (int)Math.Round(x + (ix - x) * fraction), py = (int)Math.Round(y + (iy - y) * fraction);
                int p = (py * w + px) * 4;
                bridgePixel?.Invoke(start, end, p / 4, fraction);
                for (int c = 0; c < 3; c++)
                {
                    double bridge = source.Pixels[start * 4 + c] * (1 - fraction) + source.Pixels[end * 4 + c] * fraction;
                    byte value = (byte)Math.Clamp(Math.Round(source.Pixels[p + c] + strength * Math.Max(0, bridge - source.Pixels[p + c])), 0, 255);
                    output[p + c] = Math.Max(output[p + c], value);
                }
            }
        }

        private void FindCompatibleEndpoint(int y, int x, int start, double contrast, double dx, double dy)
        {
            for (int distance = 2; distance <= maxGap + 1; distance++)
            {
                double ex = x + dx * distance, ey = y + dy * distance;
                if (!Inside(ex, ey, normal + 5))
                {
                    break;
                }

                double endContrast = Contrast(ex, ey, dx, dy);
                if (endContrast < Math.Max(10, contrast * .4) || Sample(ex, ey) < gray[start] - contrast * .4)
                {
                    continue;
                }

                int ix = (int)Math.Round(ex), iy = (int)Math.Round(ey);
                if (!Tangent((int)Math.Round(ex + dx * support), (int)Math.Round(ey + dy * support), out double ux, out double uy) || Math.Abs(dx * ux + dy * uy) < .985 || !Supported(ex, ey, dx, dy, endContrast))
                {
                    continue;
                }

                int end = iy * w + ix;
                DrawBridge(y, x, start, distance, ix, iy, end);
                break;
            }
        }

        private void TraceDirection(int y, int x, int start, double tx, double ty, double contrast, int sign)
        {
            double dx = tx * sign, dy = ty * sign;
            // An endpoint gradient is biased by the gap itself. Measure
            // the tangent again inside the intact segment behind it.
            if (!Tangent((int)Math.Round(x - dx * support), (int)Math.Round(y - dy * support), out double bx, out double by))
            {
                return;
            }

            double facing = dx * bx + dy * by;
            if (Math.Abs(facing) < .9)
            {
                return;
            }

            dx = bx * Math.Sign(facing);
            dy = by * Math.Sign(facing);
            if (!Inside(x + dx, y + dy) || Sample(x + dx, y + dy) > gray[start] - Math.Max(8, contrast * .2) || !Supported(x, y, -dx, -dy, contrast))
            {
                return;
            }

            FindCompatibleEndpoint(y, x, start, contrast, dx, dy);
        }

        private void InspectEndpoint(int y, int x)
        {
            int start = y * w + x;
            int background = Math.Min(Math.Max(gray[start - normal], gray[start + normal]), Math.Max(gray[start - normal * w], gray[start + normal * w]));
            if (gray[start] < background + 10 || !Tangent(x, y, out double tx, out double ty))
            {
                return;
            }

            double contrast = Contrast(x, y, tx, ty);
            if (contrast < 10)
            {
                return;
            }

            for (int sign = -1; sign <= 1; sign += 2)
            {
                TraceDirection(y, x, start, tx, ty, contrast, sign);
            }
        }
    }

    public static LinearImage FillLinear(LinearImage source, float[] sky, float[] changed, int maxGap, CancellationToken token)
    {
        var output = source.Copy();
        Fill(source.ToPixels(), maxGap, token: token, bridgePixel: (start, end, p, t) =>
        {
            if (sky[start] < .99 || sky[end] < .99 || sky[p] < .99)
            {
                return;
            }

            double a = source.Data[start * 3] + source.Data[start * 3 + 1] + source.Data[start * 3 + 2];
            double b = source.Data[end * 3] + source.Data[end * 3 + 1] + source.Data[end * 3 + 2];
            if (a <= 0 || b <= 0)
            {
                return;
            }

            for (int c = 0; c < 3; c++)
            {
                if (Math.Abs(source.Data[start * 3 + c] / a - source.Data[end * 3 + c] / b) > .25)
                {
                    return;
                }
            }

            BlendLinearBridge(source, changed, output, start, end, p, t);
        });
        return output;
    }

    private static void BlendLinearBridge(LinearImage source, float[] changed, LinearImage output, int start, int end, int p, double t)
    {
        for (int c = 0; c < 3; c++)
        {
            float bridge = (float)(source.Data[start * 3 + c] * (1 - t) + source.Data[end * 3 + c] * t);
            float value = source.Data[p * 3 + c] + .85f * Math.Max(0, bridge - source.Data[p * 3 + c]);
            if (value > output.Data[p * 3 + c])
            {
                output.Data[p * 3 + c] = value;
                changed[p] = 1;
            }
        }
    }
}
