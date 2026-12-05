using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task TestFaintStarRemovalAsync()
    {
        var frames = Enumerable.Range(0, 3).Select(FaintStarFixture).ToArray();
        var stars = TemporalTrailCleaner.DetectStars(frames[0], frames[1], frames[2], motionRadius: 2);
        foreach (var star in stars) { star.IsEnabled = true; }
        var clean = TemporalTrailCleaner.CorrectStars(frames[1], stars);
        var temporal = TemporalTrailCleaner.Correct(frames[0], frames[1], frames[2], stars);
        for (int k = 0; k < 4; k++)
        {
            int y = 20 + k * 25;
            Assert(stars.Any(t => Math.Abs(t.Y1 * 128 - y) < 5), $"Weak source {k} was not detected.");
            for (int yy = y - 7; yy <= y + 7; yy++)
            {
                for (int x = 24; x <= 40; x++)
                {
                    Assert(clean.Pixels[(yy * 128 + x) * 4] <= 36, $"Weak source {k} retained stellar light or a halo.");
                    Assert(temporal.Pixels[(yy * 128 + x) * 4] <= 36, $"Temporal correction retained weak source {k} or its halo.");
                }
            }
        }
        Assert(clean.Pixels[(116 * 128 + 60) * 4] == 200, "Weak-star selection removed the transient aircraft.");
        Assert(temporal.Pixels[(116 * 128 + 60) * 4] == 200, "Temporal weak-star correction removed the transient aircraft.");
        Assert(clean.Pixels[0] == 35 && clean.Pixels[3] == 255, "Weak-star removal changed the unmasked background or alpha.");
        var linear = LinearImage.FromPixels(frames[1]);
        TemporalTrailCleaner.RemoveStars(linear, stars);
        Assert(Math.Abs(linear.Data[(20 * 128 + 33) * 3] - LinearImage.ToLinear(35 / 255d)) < .0005, "Weak stellar light remained in the linear export.");
        var geometry = new CaptureGeometry(5, 14, new DateTime(2026, 9, 2, 21, 57, 0, DateTimeKind.Unspecified));
        Assert(geometry.StarDisplacementRadius(2200, 1467, null, null) == 1, "Transient-track stellar protection changed.");
        Assert(geometry.StarDisplacementRadius(2200, 1467, null, null, protectShortExposures: false) >= 2, "Removal matching ignored short-exposure stellar displacement.");
        VerifyStellarForegroundPreservation();
        VerifyCrowdedStarBackground();
        return Task.CompletedTask;
    }

    private static void VerifyStellarForegroundPreservation()
    {
        var image = StellarLandscapeFixture();
        SetPixel(image, 40, 40, 160);
        SetPixel(image, 80, 153, 80); // Sky directly next to the coarse skyline border.
        image.Pixels[(153 * 256 + 80) * 4 + 2] = 180; // A warm star must not become a foreground island.
        SetPixel(image, 40, 200, 160); // A compact, persistent ground highlight is not a star.
        var stars = TemporalTrailCleaner.DetectStars(image, image, image);
        foreach (var star in stars) { star.IsEnabled = true; }
        var clean = TemporalTrailCleaner.CorrectStars(image, stars);
        Assert(clean.Pixels[(40 * 256 + 40) * 4] < 160, "Landscape sky source was not removed.");
        Assert(clean.Pixels[(153 * 256 + 80) * 4] < 80, "Skyline protection retained a stellar fringe.");
        Assert(clean.Pixels[(153 * 256 + 80) * 4 + 2] < 180, "Warm stellar colour was protected as foreground.");
        Assert(clean.Pixels.AsSpan(160 * 256 * 4).SequenceEqual(image.Pixels.AsSpan(160 * 256 * 4)), "Weak-star sensitivity changed the foreground.");
        VerifyLinearStellarSky(image, stars);
        VerifySelectedStellarTemporalGuard(image, stars);
    }

    private static PixelBuffer StellarLandscapeFixture()
    {
        var image = new PixelBuffer(256, 256, new byte[256 * 256 * 4]);
        for (int y = 0; y < 256; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                int p = (y * 256 + x) * 4;
                image.Pixels[p] = y < 160 ? (byte)35 : (byte)(20 + x % 7);
                image.Pixels[p + 1] = y < 160 ? (byte)25 : (byte)(45 + x % 7);
                image.Pixels[p + 2] = y < 160 ? (byte)20 : (byte)(85 + x % 7);
                image.Pixels[p + 3] = 255;
                if (y >= 230) { image.Pixels[p] = image.Pixels[p + 1] = image.Pixels[p + 2] = 3; }
            }
        }
        return image;
    }

    private static void VerifySelectedStellarTemporalGuard(PixelBuffer image, List<TrailCandidate> stars)
    {
        var reference = new PixelBuffer(image.Width, image.Height, (byte[])image.Pixels.Clone());
        SetPixel(image, 120, 80, 100);
        stars.Add(new TrailCandidate { Kind = TrailKind.Star, X1 = 115 / 256d, X2 = 135 / 256d, Y1 = 80 / 256d, Y2 = 80 / 256d, Radius = 2 / 256d });
        var clean = TemporalTrailCleaner.Correct(reference, image, reference, stars);
        Assert(clean.Pixels[(80 * 256 + 120) * 4] < 100, "Temporal light protection retained a selected stellar peak.");
    }

    private static void VerifyLinearStellarSky(PixelBuffer image, List<TrailCandidate> stars)
    {
        var linear = LinearImage.FromPixels(image);
        int ground = (220 * 256 + 100) * 3;
        linear.Data[ground] = .1234567f;
        for (int y = 70; y < 90; y++)
        {
            for (int x = 70; x < 90; x++) { linear.Data[(y * 256 + x) * 3] = .01234567f; }
        }
        TemporalTrailCleaner.RemoveStars(linear, image, image, image, stars);
        Assert(Math.Abs(linear.Data[ground] - .1234567f) < 1e-8, "Sky refinement changed native foreground precision.");
        Assert(Math.Abs(linear.Data[(80 * 256 + 80) * 3] - .01234567f) < 1e-8, "Sky refinement quantized the linear background.");
    }

    private static void VerifyCrowdedStarBackground()
    {
        var image = Sky();
        var stars = new List<TrailCandidate>();
        foreach (int x in new[] { 20, 24, 26, 28, 30, 32, 34, 36, 40 })
        {
            SetPixel(image, x, 25, 160);
            stars.Add(new TrailCandidate { Kind = TrailKind.Star, X1 = x / 128d, X2 = x / 128d, Y1 = 25 / 128d, Y2 = 25 / 128d, Radius = 1.5 / 128 });
        }
        var clean = TemporalTrailCleaner.CorrectStars(image, stars);
        Assert(clean.Pixels[(25 * 128 + 30) * 4] == image.Pixels[0], "Neighbouring selected stars contaminated the replacement background.");
    }

    private static PixelBuffer FaintStarFixture(int frame)
    {
        var image = new PixelBuffer(128, 128, new byte[128 * 128 * 4]);
        for (int p = 0; p < 128 * 128; p++)
        {
            image.Pixels[p * 4] = image.Pixels[p * 4 + 1] = image.Pixels[p * 4 + 2] = 35;
            image.Pixels[p * 4 + 3] = 255;
        }
        double[] amplitudes = [3, 5, 8, 20];
        for (int k = 0; k < amplitudes.Length; k++)
        {
            for (int y = 10 + k * 25; y <= 30 + k * 25; y++)
            {
                for (int x = 20; x <= 45; x++)
                {
                    double distance = Math.Pow(x - 32 - frame, 2) + Math.Pow(y - 20 - k * 25, 2);
                    SetPixel(image, x, y, (byte)Math.Round(35 + amplitudes[k] * Math.Exp(-distance / 8)));
                }
            }
        }
        if (frame == 1)
        {
            for (int x = 10; x <= 110; x++) { SetPixel(image, x, 116, 200); }
        }
        return image;
    }

    private static async Task ReviewStarRemovalAsync(string input, string output, int count = 5, int? maximum = 2200)
    {
        Directory.CreateDirectory(output);
        var paths = Directory.GetFiles(input, "*.jpg").Where(p => !Path.GetFileName(p).StartsWith("StarTrailStudio", StringComparison.Ordinal)).Order().Take(count).ToArray();
        var codec = new WpfImageCodec();
        var progress = new InlineProgress<TrailAnalysisProgress>(p =>
        {
            if (p.Phase == TrailAnalysisPhase.Detecting && p.Completed % 10 == 0) { Console.WriteLine($"Analyzing {p.Completed}/{p.Total}"); }
        });
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var analysis = await new TrailAnalysisService(codec).AnalyzeAsync(paths, progress, CancellationToken.None, includeStars: true);
        ReportStarAnalysis(analysis.Sum(f => f.Count(t => t.Kind == TrailKind.Star)), timer.ElapsedMilliseconds);
        LightenAccumulator? originalStack = null, cleanedStack = null;
        var report = new List<string>();
        for (int i = 0; i < paths.Length; i++)
        {
            var image = codec.Decode(paths[i], maximum);
            foreach (var candidate in analysis[i]) { candidate.IsEnabled = candidate.Kind == TrailKind.Star; }
            var (beforeIndex, afterIndex) = ReviewNeighborIndices(i, paths.Length);
            var before = codec.Decode(paths[beforeIndex], maximum);
            var after = codec.Decode(paths[afterIndex], maximum);
            var clean = TemporalTrailCleaner.Correct(before, image, after, analysis[i]);
            originalStack ??= new LightenAccumulator(image.Width, image.Height);
            cleanedStack ??= new LightenAccumulator(image.Width, image.Height);
            originalStack.Add(image);
            cleanedStack.Add(clean);
            int radius = CaptureGeometry.Read(paths[i])?.StarDisplacementRadius(image.Width, image.Height, null, null, protectShortExposures: false) ?? 1;
            string line = $"{Path.GetFileName(paths[i])}: radius={radius}, stars={analysis[i].Count(t => t.Kind == TrailKind.Star)}, original {SkyExcess(image)}, corrected {SkyExcess(clean)}, ground {GroundDifference(image, clean)}";
            Console.WriteLine(line);
            report.Add(line);
            if (i == 2)
            {
                codec.Encode(image, Path.Combine(output, "frame-original.png"));
                codec.Encode(clean, Path.Combine(output, "frame-cleaned.png"));
                codec.Encode(TemporalTrailCleaner.Overlay(image, analysis[i]), Path.Combine(output, "frame-mask.png"));
                var protective = analysis[i].Where(t => t.Kind != TrailKind.Star).Select(t => { var copy = t.Snapshot(); copy.IsEnabled = true; return copy; });
                codec.Encode(TemporalTrailCleaner.Overlay(image, protective), Path.Combine(output, "frame-protected.png"));
            }
        }
        codec.Encode(originalStack!.Snapshot(), Path.Combine(output, "stack-original.png"));
        codec.Encode(cleanedStack!.Snapshot(), Path.Combine(output, "stack-cleaned.png"));
        report.Add($"Stack: original {SkyExcess(originalStack.Snapshot())}, cleaned {SkyExcess(cleanedStack.Snapshot())}");
        await File.WriteAllLinesAsync(Path.Combine(output, "report.txt"), report);
    }

    private static void ReportStarAnalysis(int stars, long milliseconds) => Console.WriteLine($"Analysis: {stars} masks in {milliseconds} ms; working set {System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 / (1024 * 1024)} MiB.");

    private static (int Before, int After) ReviewNeighborIndices(int index, int count) =>
        (index == 0 ? Math.Min(1, count - 1) : index - 1, index == count - 1 ? Math.Max(0, index - 1) : index + 1);

    private static string GroundDifference(PixelBuffer original, PixelBuffer clean)
    {
        long difference = 0;
        int count = 0;
        for (int p = original.Width * (int)(original.Height * .8); p < original.Width * original.Height; p++)
        {
            difference += Math.Abs(original.Pixels[p * 4] - clean.Pixels[p * 4]);
            count++;
        }
        return $"mean absolute blue change={difference / (double)count:F4}";
    }

    private static string SkyExcess(PixelBuffer image)
    {
        double Luma(int x, int y)
        {
            int p = (y * image.Width + x) * 4;
            return (image.Pixels[p] * 29 + image.Pixels[p + 1] * 150 + image.Pixels[p + 2] * 77) / 256d;
        }
        int above2 = 0, above4 = 0, above8 = 0;
        for (int y = 8; y < image.Height * .15; y++)
        {
            for (int x = 8; x < image.Width * .85; x++)
            {
                double background = (Luma(x - 5, y) + Luma(x + 5, y) + Luma(x, y - 5) + Luma(x, y + 5)) / 4;
                double excess = Luma(x, y) - background;
                if (excess > 2) { above2++; }
                if (excess > 4) { above4++; }
                if (excess > 8) { above8++; }
            }
        }
        return $"sky pixels above contrast 2/4/8: {above2}/{above4}/{above8}";
    }
}
