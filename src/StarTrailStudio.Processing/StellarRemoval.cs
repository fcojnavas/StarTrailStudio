using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public static partial class TemporalTrailCleaner
{
    public const int StellarRemovalVersion = 2;
    // Local contrast isolates compact stellar sources; support in both neighbours
    // rejects transient lights. Integral sums keep background estimation linear.
    public static List<TrailCandidate> DetectStars(PixelBuffer previous, PixelBuffer current, PixelBuffer next, int motionRadius = 1, CancellationToken token = default)
    {
        Validate(previous, current, next);
        int w = current.Width, h = current.Height;
        int radius = Math.Clamp(motionRadius, 1, Math.Max(w, h));
        var bright = StellarContrastMask(current, token, out var contrast);
        var pmax = BuildStellarSupport(previous, radius, token);
        var nmax = BuildStellarSupport(next, radius, token);
        var queue = new Queue<int>();
        var points = new List<int>();
        var stars = new List<TrailCandidate>();
        for (int seed = 0; seed < bright.Length; seed++)
        {
            if (seed % w == 0) { token.ThrowIfCancellationRequested(); }
            if (!bright[seed]) { continue; }
            points.Clear();
            bright[seed] = false;
            queue.Enqueue(seed);
            while (queue.TryDequeue(out int p))
            {
                CollectStellarComponent(w, h, bright, queue, points, p, token);
            }
            AddStellarCandidate(current, radius, (pmax, nmax, contrast), points, stars);
        }
        return ProtectStellarForeground(current, stars, token);
    }

    private static List<TrailCandidate> ProtectStellarForeground(PixelBuffer image, List<TrailCandidate> stars, CancellationToken token)
    {
        var mask = IdentifiedStellarSky(image, token);
        return mask is null ? stars : stars.Where(star => StellarMaskInsideSky(image, star, mask)).ToList();
    }

    private static float[]? IdentifiedStellarSky(PixelBuffer image, CancellationToken token)
    {
        var linear = LinearImage.FromPixels(image);
        var sky = AutomaticSkyMask.Detect(linear, token);
        // The sky detector's uniform fallback is not evidence of a landscape horizon.
        if (sky.Polygon.Skip(2).Count(p => Math.Abs(p.Y - .294) > 1e-6) < (sky.Polygon.Count - 2) / 4) { return null; }
        sky.Feather = 0;
        var mask = SkyMaskRasterizer.Rasterize(sky, image.Width, image.Height, token);
        ExtendStellarSky(linear, mask, token);
        return mask;
    }

    private static void ExtendStellarSky(LinearImage image, float[] mask, CancellationToken token)
    {
        // Refine the conservative polygon for landscapes whose foreground has
        // a distinct warm colour, following sky connected to the top edge.
        if (!HasWarmStellarForeground(image)) { return; }
        var visited = new bool[mask.Length];
        var queue = new Queue<int>();
        for (int x = 0; x < image.Width; x++) { EnqueueStellarSky(image, mask, visited, queue, x); }
        while (queue.TryDequeue(out int p))
        {
            if (p % image.Width == 0) { token.ThrowIfCancellationRequested(); }
            if (p % image.Width > 0) { EnqueueStellarSky(image, mask, visited, queue, p - 1); }
            if (p % image.Width + 1 < image.Width) { EnqueueStellarSky(image, mask, visited, queue, p + 1); }
            if (p >= image.Width) { EnqueueStellarSky(image, mask, visited, queue, p - image.Width); }
            if (p + image.Width < mask.Length) { EnqueueStellarSky(image, mask, visited, queue, p + image.Width); }
        }
        FillSmallStellarSkyHoles(image.Width, image.Height, mask, visited, token);
    }

    private static void FillSmallStellarSkyHoles(int w, int h, float[] mask, bool[] visited, CancellationToken token)
    {
        Array.Clear(visited);
        int limit = Math.Max(16, (int)Math.Ceiling(Math.Pow(Math.Max(w, h) * 2 / (double)AnalysisDimension, 2) * 4));
        var queue = new Queue<int>();
        var points = new List<int>();
        for (int seed = 0; seed < mask.Length; seed++)
        {
            if (seed % w == 0) { token.ThrowIfCancellationRequested(); }
            if (mask[seed] > .99 || visited[seed]) { continue; }
            points.Clear();
            EnqueueStellarHole(mask, visited, queue, seed);
            while (queue.TryDequeue(out int p)) { CollectStellarHole(w, mask, visited, queue, (points, limit), p, token); }
            if (IsSmallEnclosedStellarHole(w, h, points, limit))
            {
                foreach (int p in points) { mask[p] = 1; }
            }
        }
    }

    private static bool IsSmallEnclosedStellarHole(int w, int h, List<int> points, int limit) =>
        points.Count <= limit && points.All(p => p >= w && p < (h - 1) * w && p % w > 0 && p % w < w - 1);

    private static void CollectStellarHole(int w, float[] mask, bool[] visited, Queue<int> queue, (List<int> Points, int Limit) component, int p, CancellationToken token)
    {
        if (p % w == 0) { token.ThrowIfCancellationRequested(); }
        if (component.Points.Count <= component.Limit) { component.Points.Add(p); }
        if (p % w > 0) { EnqueueStellarHole(mask, visited, queue, p - 1); }
        if (p % w + 1 < w) { EnqueueStellarHole(mask, visited, queue, p + 1); }
        if (p >= w) { EnqueueStellarHole(mask, visited, queue, p - w); }
        if (p + w < mask.Length) { EnqueueStellarHole(mask, visited, queue, p + w); }
    }

    private static void EnqueueStellarHole(float[] mask, bool[] visited, Queue<int> queue, int p)
    {
        if (visited[p] || mask[p] > .99) { return; }
        visited[p] = true;
        queue.Enqueue(p);
    }

    private static bool HasWarmStellarForeground(LinearImage image)
    {
        int warm = 0, samples = 0;
        for (int x = 0; x < image.Width; x += Math.Max(1, image.Width / 96))
        {
            if (WarmStellarForeground(image, x, image.Height * 3 / 4)) { warm++; }
            samples++;
        }
        return warm >= samples * .75;
    }

    private static void EnqueueStellarSky(LinearImage image, float[] mask, bool[] visited, Queue<int> queue, int p)
    {
        if (visited[p]) { return; }
        visited[p] = true;
        if (mask[p] < .99 && WarmStellarForeground(image, p % image.Width, p / image.Width)) { return; }
        mask[p] = 1;
        queue.Enqueue(p);
    }

    private static bool WarmStellarForeground(LinearImage image, int x, int y)
    {
        double red = 0, blue = 0;
        for (int yy = Math.Max(0, y - 1); yy <= Math.Min(image.Height - 1, y + 1); yy++)
        {
            for (int xx = Math.Max(0, x - 1); xx <= Math.Min(image.Width - 1, x + 1); xx++)
            {
                int p = (yy * image.Width + xx) * 3;
                red += image.Data[p];
                blue += image.Data[p + 2];
            }
        }
        return red > (blue + .0001) * 1.57;
    }

    private static bool StellarMaskInsideSky(PixelBuffer image, TrailCandidate star, float[] sky)
    {
        double radius = star.Radius * Math.Max(image.Width, image.Height);
        double left = Math.Min(star.X1, star.X2) * image.Width - radius;
        double right = Math.Max(star.X1, star.X2) * image.Width + radius;
        double top = Math.Min(star.Y1, star.Y2) * image.Height - radius;
        double bottom = Math.Max(star.Y1, star.Y2) * image.Height + radius;
        bool Inside(double x, double y) => sky[Math.Clamp((int)y, 0, image.Height - 1) * image.Width + Math.Clamp((int)x, 0, image.Width - 1)] > .99;
        return Inside(left, top) && Inside(right, top) && Inside(left, bottom) && Inside(right, bottom);
    }

    private static float[] BuildStellarSupport(PixelBuffer image, int radius, CancellationToken token)
    {
        int w = image.Width, h = image.Height;
        var mask = StellarContrastMask(image, token, out var contrast);
        var source = new float[w * h];
        var horizontal = new float[source.Length];
        var result = new float[source.Length];
        for (int p = 0; p < source.Length; p++)
        {
            if (p % w == 0) { token.ThrowIfCancellationRequested(); }
            source[p] = mask[p] ? contrast[p] : 0;
        }
        var queue = new int[Math.Max(w, h)];
        Filter(queue, radius, token, source, horizontal, new(h, w, w, 1));
        Filter(queue, radius, token, horizontal, result, new(w, h, 1, w));
        return result;
    }

    private static bool[] StellarContrastMask(PixelBuffer current, CancellationToken token, out float[] contrast)
    {
        int w = current.Width, h = current.Height, stride = w + 1;
        var sums = new double[(w + 1) * (h + 1)];
        for (int y = 0; y < h; y++)
        {
            token.ThrowIfCancellationRequested();
            double row = 0;
            for (int x = 0; x < w; x++)
            {
                row += Luma(current.Pixels, y * w + x);
                sums[(y + 1) * stride + x + 1] = sums[y * stride + x + 1] + row;
            }
        }
        var bright = new bool[w * h];
        contrast = new float[w * h];
        const int backgroundRadius = 8;
        for (int y = 0; y < h; y++)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 0; x < w; x++)
            {
                int left = Math.Max(0, x - backgroundRadius), right = Math.Min(w, x + backgroundRadius + 1);
                int top = Math.Max(0, y - backgroundRadius), bottom = Math.Min(h, y + backgroundRadius + 1);
                double background = (sums[bottom * stride + right] - sums[top * stride + right] - sums[bottom * stride + left] + sums[top * stride + left]) / ((right - left) * (bottom - top));
                // Analysis downsampling dilutes faint stellar light to just a few levels.
                contrast[y * w + x] = (float)Math.Max(0, Luma(current.Pixels, y * w + x) - background);
                bright[y * w + x] = contrast[y * w + x] > .75;
            }
        }
        return bright;
    }

    private static void CollectStellarComponent(int w, int h, bool[] bright, Queue<int> queue, List<int> points, int p, CancellationToken token)
    {
        if (points.Count % 4096 == 0) { token.ThrowIfCancellationRequested(); }
        points.Add(p);
        int x = p % w, y = p / w;
        for (int yy = Math.Max(0, y - 1); yy <= Math.Min(h - 1, y + 1); yy++)
        {
            for (int xx = Math.Max(0, x - 1); xx <= Math.Min(w - 1, x + 1); xx++)
            {
                int q = yy * w + xx;
                if (bright[q]) { bright[q] = false; queue.Enqueue(q); }
            }
        }
    }

    private static void AddStellarCandidate(PixelBuffer current, int radius, (float[] Previous, float[] Next, float[] Current) contrast, List<int> points, List<TrailCandidate> stars)
    {
        int w = current.Width, h = current.Height;
        double mx = points.Average(p => (double)(p % w)), my = points.Average(p => (double)(p / w));
        double xxSum = 0, yySum = 0, xySum = 0;
        MeasureComponentCovariance(w, points, mx, my, ref xxSum, ref yySum, ref xySum);
        double angle = .5 * Math.Atan2(2 * xySum, xxSum - yySum);
        double ux = Math.Cos(angle), uy = Math.Sin(angle);
        var (min, max, across) = MeasureComponentExtent(w, points, (mx, my), (ux, uy));
        int peak = points.MaxBy(p => contrast.Current[p]);
        // Reject broad foreground structure and lines longer than plausible stellar motion.
        if (Math.Sqrt(across / points.Count) > 3 || max - min > Math.Max(12, radius * 2 + 6)
            || Math.Min(contrast.Previous[peak], contrast.Next[peak]) < contrast.Current[peak] * .35)
        {
            return;
        }
        double maskRadius = points.Max(p => Math.Abs(-(p % w - mx) * uy + (p / w - my) * ux)) + 2.5;
        stars.Add(new TrailCandidate
        {
            X1 = (mx + min * ux) / w, Y1 = (my + min * uy) / h,
            X2 = (mx + max * ux) / w, Y2 = (my + max * uy) / h,
            Radius = maskRadius / Math.Max(w, h), Kind = TrailKind.Star,
            Confidence = .7, HasTemporalSupport = true, IsEnabled = false
        });
    }

    public static void RemoveStars(LinearImage image, IEnumerable<TrailCandidate> trails, CancellationToken token = default)
    {
        var candidates = trails.ToArray();
        if (!candidates.Any(t => t.Kind == TrailKind.Star && t.IsEnabled)) { return; }
        var source = (float[])image.Data.Clone();
        FillStars(image.Width, image.Height, candidates, (p, c) => source[p * 3 + c],
            (p, c, value) => image.Data[p * 3 + c] = (float)value, token);
    }

    public static void RemoveStars(LinearImage image, PixelBuffer previous, PixelBuffer current, PixelBuffer next, IEnumerable<TrailCandidate> trails, CancellationToken token = default)
    {
        var candidates = trails.ToArray();
        if (!candidates.Any(t => t.Kind == TrailKind.Star && t.IsEnabled)) { return; }
        if (!RefineStellarSky(previous, current, next, candidates, (p, c) => image.Data[p * 3 + c], (p, c, value) => image.Data[p * 3 + c] = (float)value, token)) { RemoveStars(image, candidates, token); }
    }

    public static PixelBuffer CorrectStars(PixelBuffer image, IEnumerable<TrailCandidate> trails, CancellationToken token = default, PixelBuffer? reference = null)
    {
        var candidates = trails.ToArray();
        if (!candidates.Any(t => t.Kind == TrailKind.Star && t.IsEnabled)) { return image; }
        var output = new PixelBuffer(image.Width, image.Height, (byte[])image.Pixels.Clone());
        if (!RefineStellarSky(reference ?? image, image, reference ?? image, candidates, (p, c) => output.Pixels[p * 4 + c], (p, c, value) => output.Pixels[p * 4 + c] = (byte)Math.Clamp(Math.Round(value), 0, 255), token)) { RemoveStars(output, candidates, token); }
        return output;
    }

    private static void RemoveStars(PixelBuffer image, TrailCandidate[] trails, CancellationToken token)
    {
        if (!trails.Any(t => t.Kind == TrailKind.Star && t.IsEnabled)) { return; }
        var source = (byte[])image.Pixels.Clone();
        FillStars(image.Width, image.Height, trails, (p, c) => source[p * 4 + c],
            (p, c, value) => image.Pixels[p * 4 + c] = (byte)Math.Clamp(Math.Round(value), 0, 255), token);
    }

    private static void FillStars(int w, int h, TrailCandidate[] trails, Func<int, int, double> read, Action<int, int, double> write, CancellationToken token)
    {
        // Preserve other detected tracks, including crossings with a stellar mask.
        var protectedPixels = new bool[w * h];
        VisitMask(w, h, trails.Where(t => t.Kind != TrailKind.Star).Select(t => { var copy = t.Snapshot(); copy.IsEnabled = true; return copy; }), p => protectedPixels[p] = true, token);
        var stellarPixels = new bool[w * h];
        VisitMask(w, h, trails.Where(t => t.Kind == TrailKind.Star), p => stellarPixels[p] = true, token);
        foreach (var star in trails.Where(t => t.Kind == TrailKind.Star && t.IsEnabled))
        {
            double vx = (star.X2 - star.X1) * w, vy = (star.Y2 - star.Y1) * h;
            double length = Math.Sqrt(vx * vx + vy * vy);
            double nx = length > 0 ? -vy / length : 1, ny = length > 0 ? vx / length : 0;
            double offset = star.Radius * Math.Max(w, h) + 2;
            VisitMask(w, h, [star], p =>
            {
                if (protectedPixels[p]) { return; }
                double x = p % w, y = Math.Floor(p / (double)w);
                double u = length > 0 ? Math.Clamp(((x - star.X1 * w) * vx + (y - star.Y1 * h) * vy) / (length * length), 0, 1) : 0;
                double cx = star.X1 * w + u * vx, cy = star.Y1 * h + u * vy;
                for (int c = 0; c < 3; c++)
                {
                    double Sample(double sign, double scale)
                    {
                        return SampleCleanStellarBackground((w, h), read, c, (stellarPixels, protectedPixels), (cx, cy), (nx * sign, ny * sign), offset * scale);
                    }
                    double Median(double a, double b, double d) => a + b + d - Math.Min(a, Math.Min(b, d)) - Math.Max(a, Math.Max(b, d));
                    double left = Median(Sample(-1, 1), Sample(-1, 1.5), Sample(-1, 2));
                    double right = Median(Sample(1, 1), Sample(1, 1.5), Sample(1, 2));
                    double blend = Math.Clamp(.5 + ((x - cx) * nx + (y - cy) * ny) / (3 * offset), 0, 1);
                    write(p, c, Math.Min(read(p, c), left * (1 - blend) + right * blend));
                }
            }, token);
        }
    }

    private static double SampleCleanStellarBackground((int Width, int Height) size, Func<int, int, double> read, int channel, (bool[] Stars, bool[] ProtectedPixels) masks, (double X, double Y) center, (double X, double Y) direction, double offset)
    {
        var (w, h) = size;
        double minimum = double.PositiveInfinity;
        for (int step = 0; step < 16; step++)
        {
            double distance = offset + step * Math.Max(1, offset / 2);
            int x = Math.Clamp((int)Math.Round(center.X + direction.X * distance), 0, w - 1);
            int y = Math.Clamp((int)Math.Round(center.Y + direction.Y * distance), 0, h - 1);
            int p = y * w + x;
            minimum = Math.Min(minimum, read(p, channel));
            if (!masks.Stars[p] && !masks.ProtectedPixels[p]) { return read(p, channel); }
        }
        return minimum;
    }

    // A spatial opening removes the remaining point-source signal below the analysis
    // threshold. A temporal guard and reviewed masks preserve transient tracks.
    private static bool RefineStellarSky(PixelBuffer previous, PixelBuffer current, PixelBuffer next, TrailCandidate[] candidates, Func<int, int, double> read, Action<int, int, double> write, CancellationToken token)
    {
        // Without independent temporal evidence, correct only the reviewed masks.
        // Reusing the current image as both neighbours cannot protect transients.
        if (ReferenceEquals(previous, current) && ReferenceEquals(next, current)) { return false; }
        var sky = IdentifiedStellarSky(current, token);
        if (sky is null) { return false; }
        int w = current.Width, h = current.Height;
        int radius = Math.Max(2, (int)Math.Ceiling(Math.Max(w, h) * 5 / (double)AnalysisDimension));
        var reference = BuildStellarReference(previous, next, radius, token);
        var preserve = new bool[w * h];
        var stellar = new bool[w * h];
        VisitMask(w, h, candidates.Where(t => t.Kind == TrailKind.Star), p => stellar[p] = true, token);
        VisitMask(w, h, candidates.Where(t => t.Kind != TrailKind.Star).Select(t => { var copy = t.Snapshot(); copy.IsEnabled = true; return copy; }), p => preserve[p] = true, token);
        for (int p = 0; p < preserve.Length; p++)
        {
            if (p % w == 0) { token.ThrowIfCancellationRequested(); }
            preserve[p] |= sky[p] < .99 || (!stellar[p] && Luma(current.Pixels, p) > reference[p] + Math.Max(3, reference[p] * .4));
        }
        // Fill every selected source: a small opening alone can retain diffuse,
        // low-contrast halos even when detection has identified the star.
        FillStars(w, h, candidates, read, write, token);
        ApplyStellarOpening((w, h), radius, preserve, read, write, token);
        return true;
    }

    private static void ApplyStellarOpening((int Width, int Height) size, int radius, bool[] preserve, Func<int, int, double> read, Action<int, int, double> write, CancellationToken token)
    {
        var (w, h) = size;
        var source = new float[w * h];
        var horizontal = new float[source.Length];
        var background = new float[source.Length];
        var queue = new int[Math.Max(w, h)];
        for (int c = 0; c < 3; c++)
        {
            for (int p = 0; p < source.Length; p++) { source[p] = -(float)read(p, c); }
            Filter(queue, radius, token, source, horizontal, new(h, w, w, 1));
            Filter(queue, radius, token, horizontal, background, new(w, h, 1, w));
            for (int p = 0; p < source.Length; p++) { source[p] = -background[p]; }
            Filter(queue, radius, token, source, horizontal, new(h, w, w, 1));
            Filter(queue, radius, token, horizontal, background, new(w, h, 1, w));
            for (int p = 0; p < source.Length; p++)
            {
                if (p % w == 0) { token.ThrowIfCancellationRequested(); }
                if (!preserve[p]) { write(p, c, Math.Min(read(p, c), background[p])); }
            }
        }
    }
}
