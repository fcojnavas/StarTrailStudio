using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;
/// <summary>Experimental measured-star similarity model; never extrapolates outside the observed pair.</summary>
public static class StellarReconstruction
{
    private static double Distance(Star s, Star t) => Math.Pow(s.X - t.X, 2) + Math.Pow(s.Y - t.Y, 2);
    public sealed record Star(double X, double Y, float R, float G, float B, double Radius)
    {
        public double Light => .2126 * R + .7152 * G + .0722 * B;
    }

    public sealed record Motion(double A, double B, double Tx, double Ty, IReadOnlyList<(Star From, Star To)> Inliers);
    public static List<Star> Detect(LinearImage image, float[] sky, CancellationToken token)
    {
        int scale = Math.Max(1, (int)Math.Ceiling(Math.Max(image.Width, image.Height) / 1600d));
        var candidates = new List<Star>();
        for (int y = 4 * scale; y < image.Height - 4 * scale; y += scale)
        {
            token.ThrowIfCancellationRequested();
            for (int x = 4 * scale; x < image.Width - 4 * scale; x += scale)
            {
                int p = y * image.Width + x;
                InspectStarCandidate(image, sky, scale, candidates, y, x, p);
            }
        }

        return candidates.OrderByDescending(s => s.Light).Take(600).ToList();
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2245", Justification = "Fixed-seed consensus sampling must be reproducible. It generates no secrets, identifiers or security decisions.")]
    public static Motion? Match(IReadOnlyList<Star> a, IReadOnlyList<Star> b, double maxDistance, double tolerance)
    {
        var pairs = new List<(Star From, Star To)>();
        foreach (var s in a)
        {
            var nearest = b.Where(t => t.Light / s.Light is > .35 and < 2.85).OrderBy(t => Distance(s, t)).Take(2).ToArray();
            FindMutualStarMatches(a, maxDistance, pairs, s, nearest);
        }

        if (pairs.Count < 6)
        {
            return null;
        }

        Motion? best = null;
        var random = new Random(7127);
        FitMotionConsensus(maxDistance, tolerance, pairs, ref best, random);
        return best is not null && best.Inliers.Count >= 6 && best.Inliers.Count >= pairs.Count * .65 ? best : null;
    }

    public static int Fill(LinearImage result, float[] mask, Motion motion, double firstExposureFraction, double lastExposureFraction, float[] changed, double weight = 1)
    {
        var reconstruction = new TrailReconstruction(result, mask, motion, firstExposureFraction, lastExposureFraction, changed, weight);
        foreach (var (a, b) in motion.Inliers)
        {
            reconstruction.ReconstructTrail(a, b);
        }

        return reconstruction.Additions;
    }

    private static void InspectStarCandidate(LinearImage image, float[] sky, int scale, List<Star> candidates, int y, int x, int p)
    {
        if (sky[p] < .99)
        {
            return;
        }

        float center = image.Luminance(p);
        double bg = 0;
        bool peak = true;
        CheckLocalMaximum(image, scale, p, center, ref peak);
        if (!peak)
        {
            return;
        }

        foreach (var (dx, dy) in new[]
        {
            (-3, 0),
            (3, 0),
            (0, -3),
            (0, 3)
        }

        )
            bg += image.Luminance(p + dy * scale * image.Width + dx * scale) / 4d;
        if (center - bg < Math.Max(.003, bg * .35))
        {
            return;
        }

        // Refine on the original grid. Single-pixel peaks are not trusted (hot pixels).
        int px = x, py = y;
        RefinePeakPosition(image, scale, y, x, ref px, ref py);
        p = py * image.Width + px;
        center = image.Luminance(p);
        int support = 0;
        CountPeakSupport(image, p, center, bg, ref support);
        if (support < 2)
        {
            return;
        }

        double horizontal = (image.Luminance(p - 1) + image.Luminance(p + 1)) / 2d - bg;
        double vertical = (image.Luminance(p - image.Width) + image.Luminance(p + image.Width)) / 2d - bg;
        double ratio = Math.Clamp(Math.Min(horizontal, vertical) / (center - bg), .02, .92);
        double radius = Math.Clamp(Math.Sqrt(-.5 / Math.Log(ratio)), .55, 2.5);
        candidates.Add(new(px, py, (float)Math.Max(0, image.Data[p * 3] - bg), (float)Math.Max(0, image.Data[p * 3 + 1] - bg), (float)Math.Max(0, image.Data[p * 3 + 2] - bg), radius));
    }

    private static void CountPeakSupport(LinearImage image, int p, float center, double bg, ref int support)
    {
        foreach (int offset in new[]
        {
            -1,
            1,
            -image.Width,
            image.Width
        }

        )
        {
            if (image.Luminance(p + offset) - bg > (center - bg) * .15)
            {
                support++;
            }
        }
    }

    private static void RefinePeakPosition(LinearImage image, int scale, int y, int x, ref int px, ref int py)
    {
        for (int v = y - scale; v <= y + scale; v++)
        {
            for (int u = x - scale; u <= x + scale; u++)
            {
                if (image.Luminance(v * image.Width + u) > image.Luminance(py * image.Width + px))
                {
                    px = u;
                    py = v;
                }
            }
        }
    }

    private static void CheckLocalMaximum(LinearImage image, int scale, int p, float center, ref bool peak)
    {
        for (int dy = -1; dy <= 1; dy++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                if ((dx != 0 || dy != 0) && image.Luminance(p + dy * scale * image.Width + dx * scale) >= center)
                {
                    peak = false;
                }
            }
        }
    }

    private sealed class TrailReconstruction(LinearImage result, float[] mask, Motion motion, double firstExposureFraction, double lastExposureFraction, float[] changed, double weight)
    {
        public int Additions { get; private set; }

        private void DrawTrailSamples(Star a, Star b, List<(double X, double Y, double T)> positions)
        {
            foreach (var (x, y, t) in positions)
            {
                double radius = Math.Min(a.Radius, b.Radius);
                int r = (int)Math.Ceiling(radius * 2);
                for (int py = Math.Max(0, (int)y - r); py <= Math.Min(result.Height - 1, (int)y + r); py++)
                {
                    for (int px = Math.Max(0, (int)x - r); px <= Math.Min(result.Width - 1, (int)x + r); px++)
                    {
                        int p = py * result.Width + px;
                        if (mask[p] < .99)
                        {
                            continue;
                        }

                        double gain = Math.Exp(-((px - x) * (px - x) + (py - y) * (py - y)) / (2 * radius * radius)) * weight;
                        float rr = (float)((a.R + (b.R - a.R) * t) * gain), gg = (float)((a.G + (b.G - a.G) * t) * gain), bb = (float)((a.B + (b.B - a.B) * t) * gain);
                        float l = .2126f * rr + .7152f * gg + .0722f * bb;
                        if (l <= result.Luminance(p))
                        {
                            continue;
                        }

                        result.Data[p * 3] = rr;
                        result.Data[p * 3 + 1] = gg;
                        result.Data[p * 3 + 2] = bb;
                        changed[p] = 1;
                        Additions++;
                    }
                }
            }
        }

        public void ReconstructTrail(Star a, Star b)
        {
            double distance = Math.Sqrt(Math.Pow(b.X - a.X, 2) + Math.Pow(b.Y - a.Y, 2));
            if (distance < 1)
            {
                return;
            }

            int steps = Math.Max(2, (int)Math.Ceiling(distance * 2));
            var positions = new List<(double X, double Y, double T)>();
            bool valid = true;
            BuildTrailSamples(a, b, steps, positions, ref valid);
            if (!valid)
            {
                return;
            }

            DrawTrailSamples(a, b, positions);
        }

        private void BuildTrailSamples(Star a, Star b, int steps, List<(double X, double Y, double T)> positions, ref bool valid)
        {
            double angle = Math.Atan2(motion.B, motion.A);
            double den = Math.Pow(1 - motion.A, 2) + motion.B * motion.B;
            double cx = den > 1e-8 ? ((1 - motion.A) * motion.Tx - motion.B * motion.Ty) / den : 0;
            double cy = den > 1e-8 ? (motion.B * motion.Tx + (1 - motion.A) * motion.Ty) / den : 0;
            for (int n = 1; n < steps; n++)
            {
                double t = n / (double)steps;
                if (t < firstExposureFraction || t > 1 - lastExposureFraction)
                {
                    continue;
                }

                double x = a.X + (b.X - a.X) * t, y = a.Y + (b.Y - a.Y) * t;
                if (den > 1e-8 && Math.Abs(angle) > 1e-5)
                {
                    x = cx + Math.Cos(angle * t) * (a.X - cx) - Math.Sin(angle * t) * (a.Y - cy);
                    y = cy + Math.Sin(angle * t) * (a.X - cx) + Math.Cos(angle * t) * (a.Y - cy);
                }

                int px = (int)Math.Round(x), py = (int)Math.Round(y);
                if (!IsUnobstructedSky(px, py))
                {
                    valid = false;
                    break;
                }

                positions.Add((x, y, t));
            }
        }

        private bool IsUnobstructedSky(int x, int y) =>
            x >= 0 && y >= 0 && x < result.Width && y < result.Height && mask[y * result.Width + x] >= .99;
    }

    private static void FitMotionConsensus(double maxDistance, double tolerance, List<(Star From, Star To)> pairs, ref Motion? best, Random random)
    {
        for (int trial = 0; trial < 256; trial++)
        {
            var p = pairs[random.Next(pairs.Count)];
            var q = pairs[random.Next(pairs.Count)];
            double dx = q.From.X - p.From.X, dy = q.From.Y - p.From.Y, ux = q.To.X - p.To.X, uy = q.To.Y - p.To.Y;
            double den = dx * dx + dy * dy;
            if (den < maxDistance * maxDistance)
            {
                continue;
            }

            double aa = (ux * dx + uy * dy) / den, bb = (uy * dx - ux * dy) / den;
            if (Math.Abs(aa * aa + bb * bb - 1) > .02)
            {
                continue;
            }

            double tx = p.To.X - aa * p.From.X + bb * p.From.Y, ty = p.To.Y - bb * p.From.X - aa * p.From.Y;
            var inliers = pairs.Where(m => Math.Pow(aa * m.From.X - bb * m.From.Y + tx - m.To.X, 2) + Math.Pow(bb * m.From.X + aa * m.From.Y + ty - m.To.Y, 2) < tolerance * tolerance).ToList();
            if (best is null || inliers.Count > best.Inliers.Count)
            {
                best = new(aa, bb, tx, ty, inliers);
            }
        }
    }

    private static void FindMutualStarMatches(IReadOnlyList<Star> a, double maxDistance, List<(Star From, Star To)> pairs, Star s, Star[] nearest)
    {
        if (nearest.Length == 0 || Distance(s, nearest[0]) > maxDistance * maxDistance)
        {
            return;
        }

        if (nearest.Length > 1 && Distance(s, nearest[0]) > .6 * Distance(s, nearest[1]))
        {
            return;
        }

        var t = nearest[0];
        double sa = s.R + s.G + s.B, sb = t.R + t.G + t.B;
        if (Math.Abs(s.R / sa - t.R / sb) > .2 || Math.Abs(s.G / sa - t.G / sb) > .2 || Math.Abs(s.B / sa - t.B / sb) > .2 || Math.Max(s.Radius, t.Radius) > Math.Min(s.Radius, t.Radius) * 1.8)
        {
            return;
        }

        if (a.MinBy(u => Distance(u, t)) != s)
        {
            return;
        }

        pairs.Add((s, t));
    }
}

