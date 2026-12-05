using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public static partial class TemporalTrailCleaner
{
    public const int AnalysisDimension = 2200;
    public static List<TrailCandidate> Detect(PixelBuffer previous, PixelBuffer current, PixelBuffer next, CancellationToken cancellationToken = default, double excessThreshold = 7, int stellarMotionRadius = 1, bool includeShortCandidates = false)
    {
        Validate(previous, current, next);
        int w = current.Width, h = current.Height;
        var residual = new bool[w * h];
        var stellarReference = stellarMotionRadius > 1 ? BuildStellarReference(previous, next, stellarMotionRadius, cancellationToken) : null;
        // Reject stars present in either neighbour, including small stellar displacement.
        for (int y = 2; y < h - 2; y++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            for (int x = 2; x < w - 2; x++)
            {
                MeasureResidualPixel(previous, current, next, excessThreshold, residual, stellarReference, y * w + x);
            }
        }

        var visited = new bool[residual.Length];
        var queue = new Queue<int>();
        var points = new List<int>();
        var result = new List<TrailCandidate>();
        for (int seed = 0; seed < residual.Length; seed++)
        {
            if (seed % w == 0)
            {
                cancellationToken.ThrowIfCancellationRequested();
            }

            if (!residual[seed] || visited[seed])
            {
                continue;
            }

            points.Clear();
            queue.Enqueue(seed);
            visited[seed] = true;
            while (queue.TryDequeue(out int p))
            {
                CollectResidualComponent(cancellationToken, (w, h), residual, visited, queue, points, p);
            }

            ClassifyResidualComponent(previous, current, next, includeShortCandidates, points, result);
        }

        // Keep the ordinary detections independent from the provisional short-track pool.
        // A tiny neighbouring residual must not change an already valid mask or its eligibility.
        return includeShortCandidates ? MergeFragments(result.Where(t => !t.RequiresSequenceSupport).ToList(), w, h).Concat(MergeFragments(result.Where(t => t.RequiresSequenceSupport).ToList(), w, h)).ToList() : MergeFragments(result, w, h);
    }

    private static float[] BuildStellarReference(PixelBuffer previous, PixelBuffer next, int radius, CancellationToken token)
    {
        int w = previous.Width, h = previous.Height;
        var source = new float[w * h];
        var horizontal = new float[source.Length];
        var result = new float[source.Length];
        for (int p = 0; p < source.Length; p++)
        {
            if (p % w == 0)
            {
                token.ThrowIfCancellationRequested();
            }

            source[p] = (float)Math.Max(Luma(previous.Pixels, p), Luma(next.Pixels, p));
        }

        // Separable sliding maxima keep the cost linear even for long exposures.
        var queue = new int[Math.Max(w, h)];
        Filter(queue, radius, token, source, horizontal, new(h, w, w, 1));
        Filter(queue, radius, token, horizontal, result, new(w, h, 1, w));
        return result;
    }

    // Join close, collinear pieces only. Do not join intersecting or parallel tracks.
    public static List<TrailCandidate> MergeFragments(List<TrailCandidate> candidates, int width, int height)
    {
        var result = new List<TrailCandidate>(candidates);
        for (int i = 0; i < result.Count; i++)
        {
            int j = i + 1;
            while (j < result.Count)
            {
                var merged = MergePair(result[i], result[j], width, height);
                if (merged is null)
                {
                    j++;
                    continue;
                }

                result[i] = merged;
                result.RemoveAt(j);
                j = i + 1;
            }
        }

        return result;
    }

    private readonly record struct TrailProfile((double X, double Y) Center, (double X, double Y) Direction, double Min, double Max, double Radius);
    private static bool HasNewLineContrast(PixelBuffer previous, PixelBuffer current, PixelBuffer next, TrailProfile profile)
    {
        var (mx, my) = profile.Center;
        var (ux, uy) = profile.Direction;
        double min = profile.Min, max = profile.Max, radius = profile.Radius;
        (double Contrast, double Background) Measure(PixelBuffer image)
        {
            double centers = 0, sides = 0;
            int count = 0;
            double Sample(double x, double y) => Luma(image.Pixels, Math.Clamp((int)Math.Round(y), 0, image.Height - 1) * image.Width + Math.Clamp((int)Math.Round(x), 0, image.Width - 1));
            for (double t = min; t <= max; t++)
            {
                double x = mx + t * ux, y = my + t * uy;
                double center = 0;
                for (int d = -1; d <= 1; d++)
                {
                    center = Math.Max(center, Sample(x - uy * d, y + ux * d));
                }

                double offset = radius + 4;
                sides += (Sample(x - uy * offset, y + ux * offset) + Sample(x + uy * offset, y - ux * offset)) / 2;
                centers += center;
                count++;
            }

            return ((centers - sides) / count, Math.Max(1, sides / count));
        }

        var c = Measure(current);
        var p = Measure(previous);
        var n = Measure(next);
        double reference = Math.Max(p.Contrast * c.Background / p.Background, n.Contrast * c.Background / n.Background);
        return c.Contrast > 5 && c.Contrast > Math.Max(0, reference) * 1.8 + 3;
    }

    public static PixelBuffer Correct(PixelBuffer previous, PixelBuffer current, PixelBuffer next, IEnumerable<TrailCandidate> trails, CancellationToken cancellationToken = default)
    {
        Validate(previous, current, next);
        var output = new PixelBuffer(current.Width, current.Height, (byte[])current.Pixels.Clone());
        var candidates = trails.ToArray();
        VisitMask(current, candidates.Where(t => t.Kind != TrailKind.Star), (p) =>
        {
            // Only replace transient excess. Static foreground and persistent stars remain intact.
            if (Luma(current.Pixels, p) <= Math.Max(Luma(previous.Pixels, p), Luma(next.Pixels, p)) + 3)
            {
                return;
            }

            int i = p * 4;
            for (int c = 0; c < 3; c++)
            {
                output.Pixels[i + c] = Math.Max(previous.Pixels[i + c], next.Pixels[i + c]);
            }
        }, cancellationToken);
        if (candidates.Any(t => t.Kind == TrailKind.Star && t.IsEnabled)
            && !RefineStellarSky(previous, current, next, candidates, (p, c) => output.Pixels[p * 4 + c], (p, c, value) => output.Pixels[p * 4 + c] = (byte)Math.Clamp(Math.Round(value), 0, 255), cancellationToken))
        {
            RemoveStars(output, candidates, cancellationToken);
        }
        return output;
    }

    public static PixelBuffer Overlay(PixelBuffer current, IEnumerable<TrailCandidate> trails)
    {
        var output = new PixelBuffer(current.Width, current.Height, (byte[])current.Pixels.Clone());
        foreach (TrailCandidate trail in trails.Where(t => t.IsEnabled))
        {
            var (r, g, b) = trail.Kind switch
            {
                TrailKind.Aircraft => (255, 153, 85),
                TrailKind.Satellite => (64, 207, 255),
                TrailKind.Asteroid => (218, 133, 255),
                TrailKind.Star => (128, 230, 160),
                _ => (255, 224, 102)
            };
            VisitMask(current, [trail], p =>
            {
                output.Pixels[p * 4] = (byte)(current.Pixels[p * 4] * .3 + b * .7);
                output.Pixels[p * 4 + 1] = (byte)(current.Pixels[p * 4 + 1] * .3 + g * .7);
                output.Pixels[p * 4 + 2] = (byte)(current.Pixels[p * 4 + 2] * .3 + r * .7);
            }, CancellationToken.None);
        }

        return output;
    }

    private static void VisitMask(PixelBuffer current, IEnumerable<TrailCandidate> trails, Action<int> visit, CancellationToken cancellationToken)
        => VisitMask(current.Width, current.Height, trails, visit, cancellationToken);

    private static void VisitMask(int w, int h, IEnumerable<TrailCandidate> trails, Action<int> visit, CancellationToken cancellationToken)
    {
        foreach (TrailCandidate t in trails.Where(t => t.IsEnabled))
        {
            if (!double.IsFinite(t.X1 + t.X2 + t.Y1 + t.Y2 + t.Radius) || t.Radius <= 0 || t.Radius > .1 || Math.Abs(t.X1) > 2 || Math.Abs(t.X2) > 2 || Math.Abs(t.Y1) > 2 || Math.Abs(t.Y2) > 2)
            {
                continue;
            }

            double ax = t.X1 * w, ay = t.Y1 * h, bx = t.X2 * w, by = t.Y2 * h;
            double radius = t.Radius * Math.Max(w, h), vx = bx - ax, vy = by - ay;
            int x0 = Math.Max(0, (int)Math.Floor(Math.Min(ax, bx) - radius));
            int x1 = Math.Min(w - 1, (int)Math.Ceiling(Math.Max(ax, bx) + radius));
            int y0 = Math.Max(0, (int)Math.Floor(Math.Min(ay, by) - radius));
            int y1 = Math.Min(h - 1, (int)Math.Ceiling(Math.Max(ay, by) + radius));
            for (int y = y0; y <= y1; y++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                VisitTrailPixels(visit, w, new((ax, ay), (vx, vy), 0, 1, radius), (x0, x1), y);
            }
        }
    }

    private static double Luma(byte[] bytes, int pixel)
    {
        int p = pixel * 4;
        return (bytes[p] * 29 + bytes[p + 1] * 150 + bytes[p + 2] * 77) / 256d;
    }

    private static void Validate(PixelBuffer previous, PixelBuffer current, PixelBuffer next)
    {
        if (previous.Width != current.Width || next.Width != current.Width || previous.Height != current.Height || next.Height != current.Height)
        {
            throw new ArgumentException("All neighbouring frames must have the same dimensions.");
        }
    }

    private static void VisitTrailPixels(Action<int> visit, int w, TrailProfile profile, (int Start, int End) columns, int y)
    {
        var (ax, ay) = profile.Center;
        var (vx, vy) = profile.Direction;
        double radius = profile.Radius, lengthSquared = vx * vx + vy * vy;
        var (x0, x1) = columns;
        for (int x = x0; x <= x1; x++)
        {
            double u = lengthSquared == 0 ? 0 : Math.Clamp(((x - ax) * vx + (y - ay) * vy) / lengthSquared, 0, 1);
            if (Math.Pow(x - ax - u * vx, 2) + Math.Pow(y - ay - u * vy, 2) <= radius * radius)
            {
                visit(y * w + x);
            }
        }
    }

    private static void UpdateSlidingMaximum(int[] queue, int radius, int length, ref int head, int tail, int i, out int end)
    {
        while (head < tail && queue[head] < i - radius)
        {
            head++;
        }

        end = (int)Math.Min(length - 1L, (long)i + radius);
    }

    private static void CollectResidualComponent(CancellationToken cancellationToken, (int Width, int Height) dimensions, bool[] residual, bool[] visited, Queue<int> queue, List<int> points, int p)
    {
        var (w, h) = dimensions;
        if (points.Count % 4096 == 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
        }

        points.Add(p);
        int x = p % w, y = p / w;
        // Bridge short gaps in blinking lights without connecting distant stars.
        for (int dy = -3; dy <= 3; dy++)
        {
            for (int dx = -3; dx <= 3; dx++)
            {
                QueueResidualNeighbor(w, h, residual, visited, queue, x + dx, y + dy);
            }
        }
    }

    private static void MeasureResidualPixel(PixelBuffer previous, PixelBuffer current, PixelBuffer next, double excessThreshold, bool[] residual, float[]? stellarReference, int p)
    {
        int w = current.Width;
        double value = Luma(current.Pixels, p);
        if (value < 18)
        {
            return;
        }

        double reference = stellarReference?[p] ?? 0;
        for (int dy = -1; stellarReference is null && dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int q = p + dy * w + dx;
                reference = Math.Max(reference, Math.Max(Luma(previous.Pixels, q), Luma(next.Pixels, q)));
            }
        }

        residual[p] = value - reference >= excessThreshold;
    }

    private static void ClassifyResidualComponent(PixelBuffer previous, PixelBuffer current, PixelBuffer next, bool includeShortCandidates, List<int> points, List<TrailCandidate> result)
    {
        int w = current.Width, h = current.Height;
        if (points.Count < (includeShortCandidates ? 3 : 10))
        {
            return;
        }

        double mx = points.Average(p => (double)(p % w)), my = points.Average(p => (double)(p / w));
        double xxSum = 0, yySum = 0, xySum = 0;
        MeasureComponentCovariance(w, points, mx, my, ref xxSum, ref yySum, ref xySum);
        double angle = .5 * Math.Atan2(2 * xySum, xxSum - yySum);
        double ux = Math.Cos(angle), uy = Math.Sin(angle);
        var (min, max, across) = MeasureComponentExtent(w, points, (mx, my), (ux, uy));
        double length = max - min, thickness = Math.Sqrt(across / points.Count);
        bool aircraftLights;
        bool broadTrack;
        IsBroadAircraftTrack(current, points, length, thickness, out aircraftLights, out broadTrack);
        if (!HasTrailShape(length, thickness, includeShortCandidates, broadTrack))
        {
            return;
        }

        // A change in illumination can make stationary masonry look transient.
        // Compare line contrast relative to its flanks, compensating local brightness.
        double[] widths = points.Select(p => Math.Abs(-(p % w - mx) * uy + (p / w - my) * ux)).Order().ToArray();
        // Robust cross-track extent plus a subpixel allowance. A few crossing-star
        // pixels must not make every thin trail inherit a broad correction mask.
        double radius = Math.Max(1, widths[(int)((widths.Length - 1) * .95)] + .75);
        if (!HasNewLineContrast(previous, current, next, new((mx, my), (ux, uy), min, max, radius)))
        {
            return;
        }

        result.Add(new TrailCandidate { X1 = (mx + (min - 2) * ux) / w, Y1 = (my + (min - 2) * uy) / h, X2 = (mx + (max + 2) * ux) / w, Y2 = (my + (max + 2) * uy) / h, Radius = radius / Math.Max(w, h), Confidence = Math.Clamp(1 - thickness / Math.Max(1, length / 8), 0, 1), RequiresSequenceSupport = points.Count < 10 || length < 12 || length / Math.Max(1, thickness) < 8, Kind = aircraftLights ? TrailKind.Aircraft : TrailKind.Unknown });
    }

    private static bool HasTrailShape(double length, double thickness, bool includeShortCandidates, bool broadTrack) =>
        length >= (includeShortCandidates ? 3 : 12) && length / Math.Max(1, thickness) >= (includeShortCandidates ? 2.5 : 8) && (thickness <= 3 || broadTrack);

    private static TrailCandidate? MergePair(TrailCandidate a, TrailCandidate b, int width, int height)
    {
        double ax = a.X1 * width, ay = a.Y1 * height;
        double vx = (a.X2 - a.X1) * width, vy = (a.Y2 - a.Y1) * height;
        double bx = (b.X2 - b.X1) * width, by = (b.Y2 - b.Y1) * height;
        double length = Math.Sqrt(vx * vx + vy * vy), otherLength = Math.Sqrt(bx * bx + by * by);
        if (length == 0 || otherLength == 0 || Math.Abs(vx * bx + vy * by) / (length * otherLength) < .998)
        {
            return null;
        }

        double ux = vx / length, uy = vy / length;
        double x1 = b.X1 * width - ax, y1 = b.Y1 * height - ay, x2 = b.X2 * width - ax, y2 = b.Y2 * height - ay;
        double across = Math.Max(Math.Abs(x1 * uy - y1 * ux), Math.Abs(x2 * uy - y2 * ux));
        if (across > 1.5)
        {
            return null;
        }

        double start = Math.Min(x1 * ux + y1 * uy, x2 * ux + y2 * uy);
        double end = Math.Max(x1 * ux + y1 * uy, x2 * ux + y2 * uy);
        if (start - length > 8 || -end > 8)
        {
            return null;
        }

        double min = Math.Min(0, start), max = Math.Max(length, end);
        return new TrailCandidate
        {
            X1 = (ax + min * ux) / width,
            Y1 = (ay + min * uy) / height,
            X2 = (ax + max * ux) / width,
            Y2 = (ay + max * uy) / height,
            Radius = Math.Max(a.Radius, b.Radius) + across / Math.Max(width, height),
            Confidence = Math.Min(a.Confidence, b.Confidence),
            RequiresSequenceSupport = a.RequiresSequenceSupport || b.RequiresSequenceSupport,
            Kind = a.Kind == TrailKind.Aircraft || b.Kind == TrailKind.Aircraft ? TrailKind.Aircraft : TrailKind.Unknown
        };
    }

    private static void QueueResidualNeighbor(int w, int h, bool[] residual, bool[] visited, Queue<int> queue, int xx, int yy)
    {
        if (xx < 0 || xx >= w || yy < 0 || yy >= h)
        {
            return;
        }

        int q = yy * w + xx;
        if (!residual[q] || visited[q])
        {
            return;
        }

        visited[q] = true;
        queue.Enqueue(q);
    }

    private static (double Min, double Max, double Across) MeasureComponentExtent(int w, List<int> points, (double X, double Y) center, (double X, double Y) direction)
    {
        var (mx, my) = center;
        var (ux, uy) = direction;
        double min = double.MaxValue, max = double.MinValue, across = 0;
        foreach (int p in points)
        {
            double x = p % w - mx, y = p / w - my;
            double along = x * ux + y * uy;
            min = Math.Min(min, along);
            max = Math.Max(max, along);
            across += Math.Pow(-x * uy + y * ux, 2);
        }

        return (min, max, across);
    }

    private static void MeasureComponentCovariance(int w, List<int> points, double mx, double my, ref double xxSum, ref double yySum, ref double xySum)
    {
        foreach (int p in points)
        {
            double x = p % w - mx, y = p / w - my;
            xxSum += x * x;
            yySum += y * y;
            xySum += x * y;
        }
    }

    private readonly record struct ScanLayout(int Lines, int Length, int LineStride, int Step);
    private static void Filter(int[] queue, int radius, CancellationToken token, float[] input, float[] output, ScanLayout scan)
    {
        var (lines, length, lineStride, step) = scan;
        for (int line = 0; line < lines; line++)
        {
            token.ThrowIfCancellationRequested();
            int head = 0, tail = 0, added = -1, start = line * lineStride;
            for (int i = 0; i < length; i++)
            {
                int end;
                UpdateSlidingMaximum(queue, radius, length, ref head, tail, i, out end);
                while (added < end)
                {
                    added++;
                    AddSlidingSample(queue, input, start, step, head, ref tail, added);
                }

                output[start + i * step] = input[start + queue[head] * step];
            }
        }
    }

    private static void AddSlidingSample(int[] queue, float[] input, int start, int step, int head, ref int tail, int added)
    {
        while (head < tail && input[start + queue[tail - 1] * step] <= input[start + added * step])
        {
            tail--;
        }

        queue[tail++] = added;
    }

    private static void IsBroadAircraftTrack(PixelBuffer current, List<int> points, double length, double thickness, out bool aircraftLights, out bool broadTrack)
    {
        aircraftLights = points.Count(p => current.Pixels[p * 4 + 2] > Math.Max(current.Pixels[p * 4], current.Pixels[p * 4 + 1]) + 18) >= Math.Max(3, points.Count / 10);
        broadTrack = length >= 80 && length / Math.Max(1, thickness) >= 20 && thickness <= 12 && (aircraftLights || points.Count(p => Luma(current.Pixels, p) >= 100) >= points.Count / 5);
    }
}
