using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

/// <summary>Editable sky selection retaining fine foreground silhouettes and enclosed sky openings.</summary>
public static class AutomaticSkyMask
{
    private static readonly (int X, int Y)[] EdgeOffsets = [(-4, 0), (4, 0), (0, -4), (0, 4)];

    private readonly record struct Sample(double Level, double RedBlue, double GreenBlue);

    public static SkyMask Detect(LinearImage image, CancellationToken token = default)
    {
        ArgumentNullException.ThrowIfNull(image);
        token.ThrowIfCancellationRequested();
        double gain = AnalysisGain(image);
        var sky = ReferenceSky(image, gain);
        var foreground = new byte[image.Width * image.Height];
        ImageParallel.ForColumns(image.Width, image.Height, (start, end) =>
        {
            for (int x = start; x < end; x++)
            {
                var local = ColumnSky(image, x, gain);
                if (ColorDistance(local, sky) > .6) { local = sky; }
                ClassifyColumn(image, x, local, gain, foreground, token);
            }
        }, token);
        RetainForeground(foreground, image.Width, image.Height, token);
        return new SkyMask { Feather = 0, Polygon = SkyMaskContour.Trace(foreground, image.Width, image.Height, token) };
    }
    private static double AnalysisGain(LinearImage image)
    {
        var samples = new double[512];
        for (int i = 0; i < samples.Length; i++)
        {
            int x = Math.Min(image.Width - 1, (int)((i % 32 + .5) * image.Width / 32));
            int y = Math.Min(image.Height - 1, (int)((i / 32 + .5) * image.Height / 64));
            samples[i] = image.Luminance(y * image.Width + x);
        }
        Array.Sort(samples);
        return .1 / Math.Max(1e-12, samples[samples.Length / 2]);
    }

    private static Sample ReferenceSky(LinearImage image, double gain)
    {
        var levels = new double[32];
        var red = new double[32];
        var green = new double[32];
        for (int i = 0; i < levels.Length; i++)
        {
            var sample = ColumnSky(image, Math.Min(image.Width - 1, (int)((i + .5) * image.Width / levels.Length)), gain);
            levels[i] = sample.Level; red[i] = sample.RedBlue; green[i] = sample.GreenBlue;
        }
        Array.Sort(levels); Array.Sort(red); Array.Sort(green);
        return new(levels[16], red[16], green[16]);
    }

    private static Sample ColumnSky(LinearImage image, int x, double gain)
    {
        Span<double> levels = stackalloc double[9];
        Span<double> red = stackalloc double[9];
        Span<double> green = stackalloc double[9];
        for (int i = 0; i < levels.Length; i++)
        {
            int y = Math.Min(image.Height - 1, (int)((i + .5) * image.Height / 100));
            var sample = Measure(image, x, y, gain);
            levels[i] = sample.Level; red[i] = sample.RedBlue; green[i] = sample.GreenBlue;
        }
        levels.Sort(); red.Sort(); green.Sort();
        return new(levels[4], red[4], green[4]);
    }

    private static void ClassifyColumn(LinearImage image, int x, Sample sky, double gain, byte[] foreground, CancellationToken token)
    {
        for (int y = 0; y < image.Height; y++)
        {
            if (y % 128 == 0) { token.ThrowIfCancellationRequested(); }
            var sample = Measure(image, x, y, gain);
            bool smoothForeground = ColorDistance(sample, sky) > .65 || sample.Level < sky.Level - 1.1;
            int p = y * image.Width + x;
            var pixel = Describe(image.Data[p * 3] * gain, image.Data[p * 3 + 1] * gain, image.Data[p * 3 + 2] * gain);
            // Median samples estimate the sky; original samples retain narrow twigs and gaps.
            // Bright stellar colors must not become foreground holes.
            bool detail = IsForegroundDetail(pixel, sample, sky, smoothForeground);
            bool edge = (detail || pixel.Level < sky.Level - .6) && HasEdgeEvidence(image, x, y, pixel, gain);
            if (detail || edge) { foreground[p] = edge ? (byte)6 : (byte)1; }
            else { sky = AdaptSky(sky, sample, smoothForeground); }
        }
    }

    private static Sample AdaptSky(Sample sky, Sample sample, bool smoothForeground)
    {
        // Do not let the sky reference drift into a dark branch before its edge is detected.
        if (smoothForeground || sample.Level < sky.Level - .3) { return sky; }
        return new(sky.Level * .98 + sample.Level * .02, sky.RedBlue * .98 + sample.RedBlue * .02, sky.GreenBlue * .98 + sample.GreenBlue * .02);
    }
    private static bool IsForegroundDetail(Sample pixel, Sample sample, Sample sky, bool smoothForeground) =>
        pixel.Level < Math.Min(sky.Level - .6, sample.Level - .3) ||
        (smoothForeground && pixel.Level < sky.Level - 1.1) ||
        (ColorDistance(pixel, sky) > .65 && (smoothForeground || pixel.Level < sky.Level + .7));

    private static bool HasEdgeEvidence(LinearImage image, int x, int y, Sample pixel, double gain)
    {
        int support = 0;
        foreach (var (dx, dy) in EdgeOffsets)
        {
            int p = (Math.Clamp(y + dy, 0, image.Height - 1) * image.Width + Math.Clamp(x + dx, 0, image.Width - 1)) * 3;
            var neighbor = Describe(image.Data[p] * gain, image.Data[p + 1] * gain, image.Data[p + 2] * gain);
            if (neighbor.Level > pixel.Level + .9 || ColorDistance(neighbor, pixel) > .9) { support++; }
        }
        return support >= 2;
    }

    private static bool KeepForeground(byte[] pixels, int[] queue, int count, int width, int height)
    {
        int supported = 0;
        bool bottom = false;
        for (int i = 0; i < count; i++)
        {
            supported += pixels[queue[i]] == 7 ? 1 : 0;
            bottom |= queue[i] >= (height - 1) * width;
        }
        return count >= 3 && (bottom || supported >= Math.Max(3, count / 10));
    }

    private static void RetainForeground(byte[] pixels, int width, int height, CancellationToken token)
    {
        // Vegetation can enter through any edge or form disconnected leaves. Eight-neighbor
        // connectivity preserves diagonal twigs; isolated sensor/chroma defects stay in the sky.
        var queue = new int[pixels.Length];
        for (int p = 0; p < pixels.Length; p++)
        {
            if (p % 4096 == 0) { token.ThrowIfCancellationRequested(); }
            if (pixels[p] is not (1 or 6)) { continue; }
            int count = CollectForeground(p, pixels, queue, width, height, token);
            byte value = KeepForeground(pixels, queue, count, width, height) ? (byte)2 : (byte)4;
            for (int i = 0; i < count; i++) { pixels[queue[i]] = value; }
        }
        SelectSkyRegions(pixels, queue, width, height, token);
    }

    private static void SelectSkyRegions(byte[] pixels, int[] queue, int width, int height, CancellationToken token)
    {
        int horizon = 0;
        for (int x = 0; x < width; x++)
        {
            if (pixels[x] is 2 or 3 or 5) { continue; }
            var region = CollectSky(x, pixels, queue, width, height, token);
            horizon = Math.Max(horizon, region.LastRow);
            for (int i = 0; i < region.Count; i++) { pixels[queue[i]] = 3; }
        }
        SelectEnclosedSky(pixels, queue, width, height, horizon, token);
    }

    private static void SelectEnclosedSky(byte[] pixels, int[] queue, int width, int height, int horizon, CancellationToken token)
    {
        for (int p = 0; p < pixels.Length; p++)
        {
            if (p % 4096 == 0) { token.ThrowIfCancellationRequested(); }
            if (pixels[p] is 2 or 3 or 5) { continue; }
            var region = CollectSky(p, pixels, queue, width, height, token);
            byte value = region.LastRow <= horizon && region.Count >= 3 ? (byte)3 : (byte)5;
            for (int i = 0; i < region.Count; i++) { pixels[queue[i]] = value; }
        }
    }

    private static (int Count, int LastRow) CollectSky(int p, byte[] pixels, int[] queue, int width, int height, CancellationToken token)
    {
        int count = 0;
        VisitSky(p, pixels, queue, ref count);
        int lastRow = 0;
        for (int i = 0; i < count; i++)
        {
            if (i % 4096 == 0) { token.ThrowIfCancellationRequested(); }
            int current = queue[i];
            lastRow = Math.Max(lastRow, current / width);
            ConnectSky(current, pixels, queue, ref count, width, height);
        }
        // Keep sky through canopy openings, but reject disconnected ground pockets.
        return (count, lastRow);
    }

    private static void ConnectSky(int p, byte[] pixels, int[] queue, ref int count, int width, int height)
    {
        int x = p % width, y = p / width;
        if (x > 0) { VisitSky(p - 1, pixels, queue, ref count); }
        if (x + 1 < width) { VisitSky(p + 1, pixels, queue, ref count); }
        if (y > 0) { VisitSky(p - width, pixels, queue, ref count); }
        if (y + 1 < height) { VisitSky(p + width, pixels, queue, ref count); }
    }

    private static void VisitSky(int p, byte[] pixels, int[] queue, ref int count)
    {
        if (pixels[p] is 2 or 3 or 5) { return; }
        pixels[p] = 5;
        queue[count++] = p;
    }

    private static int CollectForeground(int p, byte[] pixels, int[] queue, int width, int height, CancellationToken token)
    {
        int count = 0;
        VisitForeground(p, pixels, queue, ref count);
        for (int i = 0; i < count; i++)
        {
            if (i % 4096 == 0) { token.ThrowIfCancellationRequested(); }
            ConnectNeighbors(queue[i], pixels, queue, ref count, width, height);
        }
        return count;
    }

    private static void ConnectNeighbors(int p, byte[] pixels, int[] queue, ref int count, int width, int height)
    {
        int x = p % width, y = p / width;
        for (int yy = Math.Max(0, y - 1); yy <= Math.Min(height - 1, y + 1); yy++)
        {
            for (int xx = Math.Max(0, x - 1); xx <= Math.Min(width - 1, x + 1); xx++)
            {
                VisitForeground(yy * width + xx, pixels, queue, ref count);
            }
        }
    }

    private static void VisitForeground(int p, byte[] pixels, int[] queue, ref int count)
    {
        if (pixels[p] is not (1 or 6)) { return; }
        pixels[p] = pixels[p] == 6 ? (byte)7 : (byte)2;
        queue[count++] = p;
    }

    private static double ColorDistance(Sample a, Sample b) => Math.Max(Math.Abs(a.RedBlue - b.RedBlue), Math.Abs(a.GreenBlue - b.GreenBlue));

    private static Sample Measure(LinearImage image, int x, int y, double gain)
    {
        // Local medians suppress stars and chroma noise in the sky reference only.
        Span<float> samples = stackalloc float[15];
        Span<double> rgb = stackalloc double[3];
        for (int c = 0; c < 3; c++)
        {
            int i = 0;
            for (int dy = -1; dy <= 1; dy++)
            {
                int yy = Math.Clamp(y + dy, 0, image.Height - 1);
                for (int dx = -2; dx <= 2; dx++)
                {
                    int xx = Math.Clamp(x + dx, 0, image.Width - 1);
                    samples[i++] = image.Data[(yy * image.Width + xx) * 3 + c];
                }
            }
            samples.Sort();
            rgb[c] = samples[7] * gain;
        }
        return Describe(rgb[0], rgb[1], rgb[2]);
    }

    private static Sample Describe(double red, double green, double blue)
    {
        double level = Math.Log(Math.Max(1e-8, .2126 * red + .7152 * green + .0722 * blue));
        return new(level, Math.Log((red + .0001) / (blue + .0001)), Math.Log((green + .0001) / (blue + .0001)));
    }
}
