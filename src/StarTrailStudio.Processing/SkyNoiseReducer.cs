using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

/// <summary>Local temporal averaging in each frame's stellar coordinates, before trail accumulation.</summary>
public sealed class SkyNoiseReducer
{
    private readonly int _count, _radius, _skyPixels;
    private readonly Func<int, LinearImage> _read;
    private readonly float[] _mask;
    private readonly float _strength;
    private readonly CancellationToken _token;
    // Only catalogs persist between frames; full-resolution storage is independent of sequence length.
    private readonly Dictionary<int, List<StellarReconstruction.Star>> _stars = [];
    private readonly Dictionary<int, SkyNoiseFrameReport> _reports = [];
    public SkyNoiseReductionReport CreateReport() => new(_count, _reports.Values.OrderBy(frame => frame.Index).ToArray());

    public SkyNoiseReducer(int count, Func<int, LinearImage> read, float[]? mask, SkyNoiseSettings settings, CancellationToken token = default)
    {
        if (count < 1 || settings.Radius is < 1 or > 4 || !double.IsFinite(settings.Strength) || settings.Strength is < 0 or > 100)
        {
            throw new ArgumentException("Invalid sky noise reduction settings / Ajustes de reducción de ruido del cielo no válidos.");
        }
        _mask = mask ?? throw new InvalidOperationException("Define a sky mask for noise reduction / Define una máscara de cielo para reducir el ruido.");
        _skyPixels = _mask.Count(value => value > 0);
        _count = count;
        _radius = settings.Radius;
        _read = read;
        _strength = settings.Enabled ? (float)(settings.Strength / 100) : 0;
        _token = token;
    }

    public LinearImage Reduce(int index)
    {
        _token.ThrowIfCancellationRequested();
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(index, _count);
        var target = _read(index);
        if (_mask.Length != target.Width * target.Height)
        {
            throw new ArgumentException("Sky mask dimensions differ / Dimensiones de máscara incompatibles.");
        }
        var result = target.Copy();
        int available = Math.Min(_count - 1, index + _radius) - Math.Max(0, index - _radius);
        if (_strength <= 0 || _count == 1)
        {
            _reports[index] = new(index, available, 0, 0, _skyPixels);
            return result;
        }
        var targetStars = Catalog(index, target);
        if (targetStars.Count < 8)
        {
            _reports[index] = new(index, available, 0, 0, _skyPixels);
            return result;
        }
        var accepted = new int[_mask.Length];
        Array.Fill(accepted, 1);
        int aligned = 0;
        for (int neighbor = Math.Max(0, index - _radius); neighbor <= Math.Min(_count - 1, index + _radius); neighbor++)
        {
            _token.ThrowIfCancellationRequested();
            if (neighbor != index && AddNeighbor(neighbor, target, targetStars, result, accepted))
            {
                aligned++;
            }
        }
        int reduced = Blend(target, result, accepted);
        _reports[index] = new(index, available, aligned, reduced, _skyPixels);
        return result;
    }

    private bool AddNeighbor(int index, LinearImage target, List<StellarReconstruction.Star> targetStars, LinearImage sum, int[] accepted)
    {
        var source = _read(index);
        if (source.Width != target.Width || source.Height != target.Height)
        {
            throw new ArgumentException("Frame dimensions differ / Dimensiones de tomas incompatibles.");
        }
        double distance = Math.Max(8, Math.Max(source.Width, source.Height) * .025);
        double scale = Math.Max(1, Math.Max(source.Width, source.Height) / 1600d);
        var match = StellarReconstruction.Match(targetStars, Catalog(index, source), distance, 1.5 * scale);
        var motion = match is null ? null : Refine(match, Math.Min(source.Width, source.Height), scale);
        if (motion is null)
        {
            return false;
        }
        ImageParallel.ForRows(target.Width, target.Height, (start, end) =>
        {
            for (int y = start; y < end; y++)
            {
                _token.ThrowIfCancellationRequested();
                for (int x = 0; x < target.Width; x++)
                {
                    AccumulatePixel(target, source, sum, accepted, motion, x, y);
                }
            }
        }, _token);
        return true;
    }

    private void AccumulatePixel(LinearImage target, LinearImage source, LinearImage sum, int[] accepted, StellarReconstruction.Motion motion, int x, int y)
    {
        int p = y * target.Width + x;
        if (_mask[p] <= 0)
        {
            return;
        }
        double sx = motion.A * x - motion.B * y + motion.Tx;
        double sy = motion.B * x + motion.A * y + motion.Ty;
        if (sx < 1 || sy < 1 || sx >= source.Width - 2 || sy >= source.Height - 2)
        {
            return;
        }
        int left = (int)sx, top = (int)sy, q = top * source.Width + left;
        // Never sample foreground or an excluded region through interpolation.
        if (!SamplingAreaIsSky(q, source.Width))
        {
            return;
        }
        float fx = (float)(sx - left), fy = (float)(sy - top);
        float r = Sample(source, q, 0, fx, fy), g = Sample(source, q, 1, fx, fy), b = Sample(source, q, 2, fx, fy);
        // Conservative RGB rejection avoids importing clouds, flashes or residual aircraft light.
        int k = p * 3;
        if (Different(target.Data[k], r) || Different(target.Data[k + 1], g) || Different(target.Data[k + 2], b))
        {
            return;
        }
        sum.Data[k] += r;
        sum.Data[k + 1] += g;
        sum.Data[k + 2] += b;
        accepted[p]++;
    }

    private static bool Different(float a, float b) => Math.Abs(a - b) > Math.Max(.025f, Math.Abs(a) * .35f);

    private bool SamplingAreaIsSky(int p, int width)
    {
        for (int y = -1; y <= 2; y++)
        {
            for (int x = -1; x <= 2; x++)
            {
                if (_mask[p + y * width + x] < .99f) { return false; }
            }
        }
        return true;
    }

    private static float Sample(LinearImage image, int p, int c, float fx, float fy)
    {
        int k = p * 3 + c, stride = image.Width * 3;
        var data = image.Data;
        float a = Cubic(data[k - stride - 3], data[k - stride], data[k - stride + 3], data[k - stride + 6], fx);
        float b = Cubic(data[k - 3], data[k], data[k + 3], data[k + 6], fx);
        float d = Cubic(data[k + stride - 3], data[k + stride], data[k + stride + 3], data[k + stride + 6], fx);
        float e = Cubic(data[k + stride * 2 - 3], data[k + stride * 2], data[k + stride * 2 + 3], data[k + stride * 2 + 6], fx);
        // Preserve stellar profiles without introducing ringing outside the local range.
        float minimum = Math.Min(Math.Min(data[k], data[k + 3]), Math.Min(data[k + stride], data[k + stride + 3]));
        float maximum = Math.Max(Math.Max(data[k], data[k + 3]), Math.Max(data[k + stride], data[k + stride + 3]));
        return Math.Clamp(Cubic(a, b, d, e, fy), minimum, maximum);
    }

    private static float Cubic(float a, float b, float c, float d, float t)
        => b + .5f * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));

    private int Blend(LinearImage target, LinearImage result, int[] accepted)
    {
        int reduced = 0;
        ImageParallel.ForRows(target.Width, target.Height, (start, end) =>
        {
            int local = 0;
            for (int p = start * target.Width; p < end * target.Width; p++)
            {
                if (accepted[p] <= 1)
                {
                    continue;
                }
                float amount = _strength * Math.Clamp(_mask[p], 0, 1);
                if (amount > 0) { local++; }
                for (int c = 0; c < 3; c++)
                {
                    int k = p * 3 + c;
                    result.Data[k] = target.Data[k] + amount * (result.Data[k] / accepted[p] - target.Data[k]);
                }
            }
            Interlocked.Add(ref reduced, local);
        }, _token);
        return reduced;
    }

    private List<StellarReconstruction.Star> Catalog(int index, LinearImage image)
    {
        if (!_stars.TryGetValue(index, out var stars))
        {
            // Bright references are spaced farther apart and avoid ambiguous nearest
            // neighbors in dense fields while the camera remains fixed.
            stars = [];
            foreach (var candidate in StellarReconstruction.Detect(image, _mask, _token).Take(120).Select(star => Centroid(image, star))
                .Where(candidate => stars.All(star => Math.Pow(star.X - candidate.X, 2) + Math.Pow(star.Y - candidate.Y, 2) >= 9)))
            {
                // Multiple peaks along one short trail must not become ambiguous
                // duplicate references after measuring their common centroid.
                stars.Add(candidate);
            }
            _stars[index] = stars;
        }
        return stars;
    }

    private StellarReconstruction.Star Centroid(LinearImage image, StellarReconstruction.Star star)
    {
        int x = (int)star.X, y = (int)star.Y;
        int radius = Math.Clamp((int)Math.Ceiling(star.Radius * 6), 4, 12);
        if (x < radius || y < radius || x + radius >= image.Width || y + radius >= image.Height)
        {
            return star;
        }
        // A wider aperture includes short trails; robust background rejection keeps
        // background noise from pulling their subpixel centroids away from the signal.
        var threshold = CentroidThreshold(image, x, y, radius);
        if (threshold is null) { return star; }
        double total = 0, xx = 0, yy = 0;
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                double weight = Math.Max(0, image.Luminance((y + dy) * image.Width + x + dx) - threshold.Value);
                total += weight;
                xx += dx * weight;
                yy += dy * weight;
            }
        }
        return total > 0 ? star with { X = x + xx / total, Y = y + yy / total } : star;
    }

    private double? CentroidThreshold(LinearImage image, int x, int y, int radius)
    {
        var border = new List<double>();
        for (int dy = -radius; dy <= radius; dy++)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                int p = (y + dy) * image.Width + x + dx;
                if (_mask[p] < .99f) { return null; }
                if (Math.Abs(dx) == radius || Math.Abs(dy) == radius) { border.Add(image.Luminance(p)); }
            }
        }
        border.Sort();
        double background = border[border.Count / 2];
        var deviations = border.Select(value => Math.Abs(value - background)).Order().ToArray();
        return background + 2 * 1.4826 * deviations[deviations.Length / 2];
    }

    private static StellarReconstruction.Motion? Refine(StellarReconstruction.Motion match, int shortSide, double scale)
    {
        var pairs = match.Inliers;
        if (pairs.Count < 8)
        {
            return null;
        }
        double x = pairs.Average(p => p.From.X), y = pairs.Average(p => p.From.Y);
        double u = pairs.Average(p => p.To.X), v = pairs.Average(p => p.To.Y);
        double denominator = 0, a = 0, b = 0;
        foreach (var p in pairs)
        {
            double dx = p.From.X - x, dy = p.From.Y - y, du = p.To.X - u, dv = p.To.Y - v;
            denominator += dx * dx + dy * dy;
            a += dx * du + dy * dv;
            b += dx * dv - dy * du;
        }
        if (denominator < pairs.Count * Math.Pow(shortSide * .1, 2))
        {
            return null; // Stars must constrain motion across an appreciable area.
        }
        a /= denominator;
        b /= denominator;
        double tx = u - a * x + b * y, ty = v - b * x - a * y;
        double error = pairs.Average(p => Math.Pow(a * p.From.X - b * p.From.Y + tx - p.To.X, 2)
            + Math.Pow(b * p.From.X + a * p.From.Y + ty - p.To.Y, 2));
        return error <= .36 * scale * scale && Math.Abs(a * a + b * b - 1) <= .004
            ? new(a, b, tx, ty, pairs) : null;
    }
}
