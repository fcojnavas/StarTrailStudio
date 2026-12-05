using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public readonly record struct FrameShift(int X, int Y);
// Translation registration against broad structure in the lower half of the
// reference. Sparse points (stars) are deliberately not registration features.
public sealed class FrameAlignment
{
    private readonly PixelBuffer _reference;
    private readonly int _scale, _width, _height;
    private readonly byte[] _small;
    private readonly List<(int X, int Y)> _patches = [];
    private const int Radius = 4, Search = 8;
    public FrameAlignment(PixelBuffer reference, CancellationToken token = default)
    {
        _reference = reference;
        _scale = Math.Max(1, (int)Math.Ceiling(Math.Max(reference.Width, reference.Height) / 512d));
        _width = reference.Width / _scale;
        _height = reference.Height / _scale;
        _small = Reduce(reference, token);
        int margin = Radius + Search + 2;
        for (int y = Math.Max(margin, _height / 2); y < _height - margin; y += Math.Max(10, _height / 10))
        {
            for (int x = margin; x < _width - margin; x += Math.Max(12, _width / 7))
            {
                SelectReferencePatch(y, x);
            }
        }
    }

    public bool TryEstimate(PixelBuffer current, out FrameShift shift, CancellationToken token = default)
    {
        shift = default;
        if (current.Width != _reference.Width || current.Height != _reference.Height)
        {
            throw new ArgumentException("Alignment requires equal image dimensions.");
        }

        if (_patches.Count < 3)
        {
            return false;
        }

        byte[] small = Reduce(current, token);
        var matches = new List<(int X, int Y, int PatchX, int PatchY)>();
        foreach (var p in _patches)
        {
            MatchPatch(token, small, matches, p);
        }

        if (matches.Count < 3)
        {
            return false;
        }

        int mx = matches.Select(m => m.X).Order().ElementAt(matches.Count / 2);
        int my = matches.Select(m => m.Y).Order().ElementAt(matches.Count / 2);
        var agreed = matches.Where(m => Math.Abs(m.X - mx) <= 1 && Math.Abs(m.Y - my) <= 1).ToArray();
        if (agreed.Length < Math.Max(3, (int)Math.Ceiling(_patches.Count * .5)) || agreed.Max(p => p.PatchX) - agreed.Min(p => p.PatchX) < _width / 4)
        {
            return false;
        }

        RefineEstimate(current, token, mx, my, agreed, ref shift);
        return true;
    }

    private double PatchError(byte[] reference, byte[] current, int x, int y, int dx, int dy)
    {
        double sum = 0, sum2 = 0, rsum = 0, rsum2 = 0;
        for (int v = -Radius; v <= Radius; v++)
        {
            for (int u = -Radius; u <= Radius; u++)
            {
                double a = reference[(y + v) * _width + x + u];
                double d = a - current[(y + v + dy) * _width + x + u + dx];
                sum += d;
                sum2 += d * d;
                rsum += a;
                rsum2 += a * a;
            }
        }

        return Math.Max(0, sum2 - sum * sum / 81) / Math.Max(1, rsum2 - rsum * rsum / 81);
    }

    private byte[] Reduce(PixelBuffer frame, CancellationToken token)
    {
        byte[] result = new byte[_width * _height];
        for (int y = 0; y < _height; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 0; x < _width; x++)
            {
                ReducePixel(frame, result, y, x);
            }
        }

        return result;
    }

    private static int Luma(PixelBuffer frame, int x, int y)
    {
        int i = (y * frame.Width + x) * 4;
        return (frame.Pixels[i] * 29 + frame.Pixels[i + 1] * 150 + frame.Pixels[i + 2] * 77) >> 8;
    }

    public static PixelBuffer Translate(PixelBuffer frame, FrameShift shift, CancellationToken token = default)
    {
        if (shift == default)
        {
            return frame;
        }

        byte[] pixels = new byte[frame.Pixels.Length];
        int left = Math.Max(0, -shift.X), right = Math.Min(frame.Width, frame.Width - shift.X);
        for (int y = 0; y < frame.Height; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 0; x < frame.Width; x++)
            {
                pixels[(y * frame.Width + x) * 4 + 3] = 255;
            }

            if (y + shift.Y < 0 || y + shift.Y >= frame.Height || right <= left)
            {
                continue;
            }

            Buffer.BlockCopy(frame.Pixels, ((y + shift.Y) * frame.Width + left + shift.X) * 4, pixels, (y * frame.Width + left) * 4, (right - left) * 4);
        }

        return new PixelBuffer(frame.Width, frame.Height, pixels);
    }

    public static PixelBuffer Crop(PixelBuffer frame, int left, int top, int right, int bottom, CancellationToken token = default)
    {
        int width = right - left, height = bottom - top;
        if (left < 0 || top < 0 || right > frame.Width || bottom > frame.Height || width <= 0 || height <= 0)
        {
            throw new ArgumentException("Invalid common image area.");
        }

        if (width == frame.Width && height == frame.Height)
        {
            return frame;
        }

        byte[] pixels = new byte[checked(width * height * 4)];
        for (int y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();
            Buffer.BlockCopy(frame.Pixels, ((top + y) * frame.Width + left) * 4, pixels, y * width * 4, width * 4);
        }

        return new PixelBuffer(width, height, pixels);
    }

    private void MeasureRefinementError(PixelBuffer current, (int X, int Y, int PatchX, int PatchY)[] agreed, int dy, int dx, out double score)
    {
        score = 0;
        foreach (var p in agreed)
        {
            double sum = 0, sum2 = 0;
            for (int v = -3; v <= 3; v++)
            {
                for (int u = -3; u <= 3; u++)
                {
                    int x = (p.PatchX + u) * _scale, y = (p.PatchY + v) * _scale;
                    double d = Luma(_reference, x, y) - Luma(current, x + dx, y + dy);
                    sum += d;
                    sum2 += d * d;
                }
            }

            score += sum2 - sum * sum / 49;
        }
    }

    private void RefineTranslation(PixelBuffer current, CancellationToken token, (int X, int Y, int PatchX, int PatchY)[] agreed, ref int bestX, ref int bestY, int step)
    {
        token.ThrowIfCancellationRequested();
        double best = double.MaxValue;
        int centerX = bestX, centerY = bestY;
        for (int dy = centerY - step; dy <= centerY + step; dy += step)
        {
            for (int dx = centerX - step; dx <= centerX + step; dx += step)
            {
                double score;
                MeasureRefinementError(current, agreed, dy, dx, out score);
                if (score < best)
                {
                    best = score;
                    bestX = dx;
                    bestY = dy;
                }
            }
        }
    }

    private static void MeasureAlternativeMatch(int bx, int by, double[] scores, ref double alternative)
    {
        for (int dy = -Search; dy <= Search; dy++)
        {
            for (int dx = -Search; dx <= Search; dx++)
            {
                if (Math.Abs(dx - bx) > 1 || Math.Abs(dy - by) > 1)
                {
                    alternative = Math.Min(alternative, scores[(dy + Search) * (2 * Search + 1) + dx + Search]);
                }
            }
        }
    }

    private void MatchPatch(CancellationToken token, byte[] small, List<(int X, int Y, int PatchX, int PatchY)> matches, (int X, int Y) p)
    {
        token.ThrowIfCancellationRequested();
        double best = double.MaxValue;
        int bx = 0, by = 0;
        var scores = new double[(2 * Search + 1) * (2 * Search + 1)];
        for (int dy = -Search; dy <= Search; dy++)
        {
            for (int dx = -Search; dx <= Search; dx++)
            {
                double score = PatchError(_small, small, p.X, p.Y, dx, dy);
                scores[(dy + Search) * (2 * Search + 1) + dx + Search] = score;
                if (score < best)
                {
                    best = score;
                    bx = dx;
                    by = dy;
                }
            }
        }

        double alternative = double.MaxValue;
        MeasureAlternativeMatch(bx, by, scores, ref alternative);
        if (best < .35 && best + .01 < alternative * .8 && Math.Abs(bx) < Search && Math.Abs(by) < Search)
        {
            matches.Add((bx, by, p.X, p.Y));
        }
    }

    private void CountPatchContrast(int y, int x, ref int bright, ref int dark, double mean)
    {
        for (int v = -Radius; v <= Radius; v++)
        {
            for (int u = -Radius; u <= Radius; u++)
            {
                double a = _small[(y + v) * _width + x + u];
                if (a > mean + 4)
                {
                    bright++;
                }

                if (a < mean - 4)
                {
                    dark++;
                }
            }
        }
    }

    private void SelectReferencePatch(int y, int x)
    {
        double sum = 0, sum2 = 0;
        int bright = 0, dark = 0;
        for (int v = -Radius; v <= Radius; v++)
        {
            for (int u = -Radius; u <= Radius; u++)
            {
                double a = _small[(y + v) * _width + x + u];
                sum += a;
                sum2 += a * a;
            }
        }

        double mean = sum / 81, variance = sum2 / 81 - mean * mean;
        if (variance < 25)
        {
            return;
        }

        CountPatchContrast(y, x, ref bright, ref dark, mean);
        if (bright >= 20 && dark >= 20)
        {
            _patches.Add((x, y));
        }
    }

    private void ReducePixel(PixelBuffer frame, byte[] result, int y, int x)
    {
        long sum = 0;
        for (int v = 0; v < _scale; v++)
        {
            for (int u = 0; u < _scale; u++)
            {
                sum += Luma(frame, x * _scale + u, y * _scale + v);
            }
        }

        result[y * _width + x] = (byte)(sum / (_scale * _scale));
    }

    private void RefineEstimate(PixelBuffer current, CancellationToken token, int mx, int my, (int X, int Y, int PatchX, int PatchY)[] agreed, ref FrameShift shift)
    {
        // Refine to a source pixel, even when registering full-resolution images.
        int bestX = mx * _scale, bestY = my * _scale;
        for (int step = Math.Max(1, _scale); step > 0; step = step == 1 ? 0 : Math.Max(1, step / 2))
        {
            RefineTranslation(current, token, agreed, ref bestX, ref bestY, step);
        }

        shift = new FrameShift(bestX, bestY);
    }
}
