using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class SkyNoiseTests
{
    private const int Width = 256, Height = 192;
    private static SkyNoiseSettings Settings() => new() { Enabled = true, Radius = 2, Strength = 100 };
    internal static SkyMask Mask() => new() { Polygon = [new(0, 0), new(1, 0), new(1, .8), new(0, .8)], Feather = 0 };
    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    public static Task Run()
    {
        var frames = Enumerable.Range(0, 5).Select(i => Scene(i, true)).ToArray();
        float[] mask = SkyMaskRasterizer.Rasterize(Mask(), Width, Height);
        VerifyNoiseAndMotion(frames, mask);
        VerifyFallbacks(frames, mask);
        VerifyProtectedSamples(frames, mask);
        VerifyInvalidSettings(frames, mask);
        VerifyPersistenceAndPipeline(frames);
        VerifyStellarDetail(mask);
        VerifyElongatedReferences(mask);
        VerifySamplingBoundary(frames, mask);
        return Task.CompletedTask;
    }

    public static void Review(string directory, string output, bool native = false)
    {
        var paths = Directory.GetFiles(directory, "*.jpg").Order().Take(5).ToArray();
        Check(paths.Length >= 3, "Review requires at least three images.");
        Directory.CreateDirectory(output);
        var codec = new WpfImageCodec();
        LinearImage Read(int i) => codec.DecodeLinear(paths[i], native ? null : 1600);
        int center = paths.Length / 2;
        var reference = Read(center);
        var mask = AutomaticSkyMask.Detect(reference);
        var sky = SkyMaskRasterizer.Rasterize(mask, reference.Width, reference.Height);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var result = new SkyNoiseReducer(paths.Length, Read, sky, Settings()).Reduce(center);
        int changed = result.Data.Zip(reference.Data).Count(p => Math.Abs(p.First - p.Second) > 1e-7);
        codec.Encode(reference.Resample(1600, 1067).ToPixels(), Path.Combine(output, "before.png"));
        codec.Encode(result.Resample(1600, 1067).ToPixels(), Path.Combine(output, "after.png"));
        string report = $"Frames: {paths.Length}\nReference: {paths[center]}\nResolution: {result.Width} x {result.Height}\nChanged RGB samples: {changed}\nSeconds including decoding and PNG output: {clock.Elapsed.TotalSeconds:F2}\nAutomatic sky mask; visual review only, no ground-truth noise measurement.\n";
        File.WriteAllText(Path.Combine(output, "report.txt"), report);
        Console.WriteLine(report);
    }

    private static void VerifyNoiseAndMotion(LinearImage[] frames, float[] mask)
    {
        var snapshots = frames.Select(f => f.Data.ToArray()).ToArray();
        var reducer = new SkyNoiseReducer(frames.Length, i => frames[i], mask, Settings());
        var result = reducer.Reduce(2);
        var truth = Scene(2, false);
        double before = 0, after = 0;
        for (int y = 8; y < 145; y++)
        {
            for (int x = 8; x < Width - 8; x++)
            {
                int k = (y * Width + x) * 3;
                if (truth.Data[k] < .041f)
                {
                    before += Math.Pow(frames[2].Data[k] - truth.Data[k], 2);
                    after += Math.Pow(result.Data[k] - truth.Data[k], 2);
                }
            }
        }
        Check(after < before * .5, $"Aligned average did not reduce sky noise: variance ratio {after / before:F3}.");
        for (int i = 0; i < 16; i++)
        {
            var (x, y) = Position(i, 2);
            int k = ((int)Math.Round(y) * Width + (int)Math.Round(x)) * 3;
            Check(Math.Abs(result.Data[k] - truth.Data[k]) < .045, "Alignment attenuated a stellar peak excessively.");
            Check(Math.Abs((result.Data[k] - .04f) / (result.Data[k + 1] - .04f) - 1.5) < .15, "Alignment altered stellar color.");
        }
        int ground = 160 * Width * 3;
        Check(result.Data.AsSpan(ground).SequenceEqual(frames[2].Data.AsSpan(ground)), "Sky averaging modified ground.");
        for (int i = 0; i < frames.Length; i++)
        {
            Check(frames[i].Data.SequenceEqual(snapshots[i]), "Noise reduction modified an input frame.");
        }
        var stack = LinearStacker.Stack(5, reducer.Reduce, mask, false);
        foreach (int index in new[] { 0, 4 })
        {
            var (x, y) = Position(0, index);
            Check(stack.Data[((int)Math.Round(y) * Width + (int)Math.Round(x)) * 3] > .22f, "Denoising collapsed the stellar path to a single position.");
        }
        var partial = Settings();
        partial.Strength = 50;
        var blended = new SkyNoiseReducer(5, i => frames[i], mask, partial).Reduce(2);
        Check(blended.Data.Zip(result.Data).Select((p, i) => Math.Abs(p.First - (frames[2].Data[i] + p.Second) / 2)).Max() < 1e-7, "Strength is not a linear blend.");
    }

    private static void VerifyFallbacks(LinearImage[] frames, float[] mask)
    {
        var settings = Settings();
        settings.Strength = 0;
        Check(new SkyNoiseReducer(5, i => frames[i], mask, settings).Reduce(2).Data.SequenceEqual(frames[2].Data), "Zero strength changed pixels.");
        settings = Settings();
        settings.Enabled = false;
        Check(new SkyNoiseReducer(5, i => frames[i], mask, settings).Reduce(2).Data.SequenceEqual(frames[2].Data), "Disabled reduction changed pixels.");
        Check(new SkyNoiseReducer(1, _ => frames[0], mask, Settings()).Reduce(0).Data.SequenceEqual(frames[0].Data), "Single frame was altered.");
        var empty = new LinearImage(Width, Height);
        Array.Fill(empty.Data, .04f);
        Check(new SkyNoiseReducer(3, i => i == 1 ? frames[2] : empty, mask, Settings()).Reduce(1).Data.SequenceEqual(frames[2].Data), "Failed matching did not preserve the target.");
        Check(new SkyNoiseReducer(3, _ => empty, mask, Settings()).Reduce(1).Data.SequenceEqual(empty.Data), "Starless target was altered.");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        bool stopped = false;
        try { new SkyNoiseReducer(5, _ => throw new InvalidOperationException("Read after cancellation"), mask, Settings(), cancellation.Token).Reduce(2); }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "Noise reduction ignored cancellation.");
        bool rejected = false;
        try { _ = new SkyNoiseReducer(5, i => frames[i], null, Settings()); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "Noise reduction accepted an undefined sky mask.");
    }

    private static void VerifyInvalidSettings(LinearImage[] frames, float[] mask)
    {
        foreach (var settings in new[]
        {
            new SkyNoiseSettings { Radius = 0 }, new SkyNoiseSettings { Radius = 5 },
            new SkyNoiseSettings { Strength = double.NaN }, new SkyNoiseSettings { Strength = 101 }
        })
        {
            bool rejected = false;
            try { _ = new SkyNoiseReducer(5, i => frames[i], mask, settings); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid sky noise settings were accepted.");
        }
    }

    private static void VerifyProtectedSamples(LinearImage[] frames, float[] mask)
    {
        var source = frames[1].Copy();
        for (int y = 75; y < 85; y++)
        {
            for (int x = 110; x < 120; x++)
            {
                for (int c = 0; c < 3; c++) { source.Data[(y * Width + x) * 3 + c] = 1; }
            }
        }
        var reducer = new SkyNoiseReducer(2, i => i == 0 ? frames[2] : source, mask, Settings());
        var result = reducer.Reduce(0);
        int p = (80 * Width + 117) * 3;
        Check(result.Data.AsSpan(p, 3).SequenceEqual(frames[2].Data.AsSpan(p, 3)), "A bright transient leaked from an aligned neighbor.");
        var excluded = mask.ToArray();
        for (int y = 70; y < 90; y++)
        {
            for (int x = 105; x < 125; x++) { excluded[y * Width + x] = 0; }
        }
        var protectedResult = new SkyNoiseReducer(5, i => frames[i], excluded, Settings()).Reduce(2);
        Check(protectedResult.Data.AsSpan(p, 3).SequenceEqual(frames[2].Data.AsSpan(p, 3)), "Excluded sky region was changed.");
        var soft = mask.Select(v => v * .5f).ToArray();
        Check(new SkyNoiseReducer(5, i => frames[i], soft, Settings()).Reduce(2).Data.SequenceEqual(frames[2].Data), "Uncertain mask samples were used to align stars.");
    }

    private static void VerifyPersistenceAndPipeline(LinearImage[] frames)
    {
        var document = new ProjectDocument();
        Check(!document.Advanced.SkyNoise.Enabled, "Sky noise reduction must default to disabled.");
        Check(!JsonSerializer.Deserialize<ProjectDocument>("{}")!.Advanced.SkyNoise.Enabled, "Legacy projects enabled reduction.");
        document.Advanced.SkyNoise = Settings();
        document.Sky = Mask();
        var loaded = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(document))!;
        Check(loaded.Advanced.SkyNoise.Enabled && loaded.Advanced.SkyNoise.Radius == 2 && Numeric.NearlyEqual(loaded.Advanced.SkyNoise.Strength, 100), "Noise settings did not survive saving.");
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-sky-noise-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            var paths = frames.Select((frame, i) =>
            {
                string path = Path.Combine(directory, $"{i}.tiff");
                codec.EncodeLinear(frame, path);
                return path;
            }).ToArray();
            var pipeline = new FramePipeline(codec, paths, null, new(false, null, 30), CancellationToken.None);
            var renderer = new SequenceRenderer(pipeline, loaded.Advanced, loaded.Sky, CancellationToken.None);
            var settings = new TimelapseSettings { Mode = TimelapseMode.Accumulative };
            int[] indices = [4, 3, 2, 1, 0];
            float[] mask = SkyMaskRasterizer.Rasterize(loaded.Sky, Width, Height);
            var noise = new SkyNoiseReducer(5, i => pipeline.Read(indices[i]), mask, loaded.Advanced.SkyNoise);
            var expected = LinearStacker.Stack(5, noise.Reduce, mask, false);
            var actual = renderer.Render(indices, 4, settings, still: true);
            Check(actual.Data.SequenceEqual(expected.Data), "Trails pipeline skipped aligned noise reduction or changed reverse order.");
            var operations = new List<(int Index, bool Active)>();
            renderer.SkyNoiseProgress = (index, active) => operations.Add((index, active));
            var reported = renderer.Render(indices, 4, settings, still: true);
            Check(reported.Data.SequenceEqual(actual.Data), "Sky-noise progress notifications changed the processed pixels.");
            Check(operations.SequenceEqual(indices.SelectMany(index => new[] { (index, true), (index, false) })), "Sky-noise notifications did not bracket each target in processing order.");
            var plain = LinearStacker.Stack(5, i => pipeline.Read(indices[i]), mask, false);
            var video = renderer.Render(indices, 4, settings);
            Check(video.Data.SequenceEqual(plain.Data), "Trails-only reduction leaked into timelapse.");
            Check(operations.Count == indices.Length * 2, "Timelapse emitted Trails-only sky-noise progress.");
            // A cumulative output must not use future or excluded positions as averaging references.
            var first = renderer.Render(indices, 0, settings, still: true);
            Check(first.Data.SequenceEqual(pipeline.Read(indices[0]).Data), "First cumulative output used future images.");
            loaded.Advanced.Improved = true;
            settings.Comet = true;
            var improved = new SequenceRenderer(pipeline, loaded.Advanced, loaded.Sky, CancellationToken.None);
            var comet = improved.Render(indices, 4, settings, still: true);
            var expectedComet = LinearStacker.Stack(5, noise.Reduce, mask, true, i => CometFade.Weight(i, 5, 70, false));
            Check(comet.Data.SequenceEqual(expectedComet.Data), "Noise reduction disagrees with improved comet processing.");
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void VerifyStellarDetail(float[] mask)
    {
        foreach (double sigma in new[] { 1.2, .65 })
        {
            var clean = Enumerable.Range(0, 5).Select(i => Scene(i, false, sigma)).ToArray();
            var result = new SkyNoiseReducer(5, i => clean[i], mask, Settings()).Reduce(2);
            var ratios = Enumerable.Range(0, 16).Select(star =>
            {
                var position = Position(star, 2);
                var before = StellarShape(clean[2], position);
                var after = StellarShape(result, position);
                return (Peak: after.Peak / before.Peak, Flux: after.Flux / before.Flux, Width: after.Width / before.Width);
            }).ToArray();
            double width = ratios.Select(value => value.Width).Order().ElementAt(8);
            double flux = ratios.Select(value => value.Flux).Order().ElementAt(8);
            double peak = ratios.Select(value => value.Peak).Order().ElementAt(8);
            Check(width < (sigma > 1 ? 1.03 : 1.1), $"Stellar profiles broadened excessively at sigma {sigma}: width ratio {width:F4}.");
            Check(Math.Abs(flux - 1) < .03, $"Stellar flux changed excessively at sigma {sigma}: flux ratio {flux:F4}.");
            if (sigma > 1) { Check(peak > .92, $"Ordinary stellar peaks were attenuated excessively: peak ratio {peak:F4}."); }
            Check(result.Data.All(float.IsFinite) && result.Data.Min() >= clean.Min(image => image.Data.Min()) - 1e-7 && result.Data.Max() <= clean.Max(image => image.Data.Max()) + 1e-7, "Resampling introduced invalid samples or ringing beyond the input range.");
        }
    }

    private static (double Peak, double Flux, double Width) StellarShape(LinearImage image, (double X, double Y) center)
    {
        double peak = 0, flux = 0, moment = 0;
        for (int y = (int)center.Y - 8; y <= (int)center.Y + 8; y++)
        {
            for (int x = (int)center.X - 8; x <= (int)center.X + 8; x++)
            {
                double signal = Math.Max(0, image.Data[(y * Width + x) * 3 + 1] - .04f);
                peak = Math.Max(peak, signal);
                flux += signal;
                moment += signal * (Math.Pow(x - center.X, 2) + Math.Pow(y - center.Y, 2));
            }
        }
        return (peak, flux, Math.Sqrt(moment / flux));
    }

    private static void VerifyElongatedReferences(float[] mask)
    {
        var frames = Enumerable.Range(0, 5).Select(i => Scene(i, true, trail: 8)).ToArray();
        var reducer = new SkyNoiseReducer(5, i => frames[i], mask, Settings());
        for (int i = 0; i < frames.Length; i++) { reducer.Reduce(i); }
        var report = reducer.CreateReport();
        Check(report.TotalFrames == 5 && report.Frames.Count == 5 && report.ReducedFrames == 5 && report.SkippedFrames == 0, "Short stellar trails did not provide usable alignment for every frame.");
        Check(report.Coverage is > .8 and <= 1, "Noise report did not measure usable sky coverage.");
        Check(report.Frames.All(frame => frame.AlignedNeighbors > 0 && frame.AlignedNeighbors <= frame.AvailableNeighbors && frame.ReducedPixels > 0), "Noise report miscounted aligned neighbors or treated pixels.");
        reducer.Reduce(2);
        Check(reducer.CreateReport().Frames.Count == 5, "Repeated stacking passes duplicated report entries.");
        var empty = new LinearImage(Width, Height);
        Array.Fill(empty.Data, .04f);
        var skipped = new SkyNoiseReducer(3, _ => empty, mask, Settings());
        for (int i = 0; i < 3; i++) { skipped.Reduce(i); }
        Check(skipped.CreateReport() is { ReducedFrames: 0, SkippedFrames: 3, Coverage: 0 }, "Starless photos were reported as treated.");
    }

    private static void VerifySamplingBoundary(LinearImage[] frames, float[] mask)
    {
        var excluded = mask.ToArray();
        for (int y = 70; y <= 90; y++)
        {
            for (int x = 120; x <= 130; x++) { excluded[y * Width + x] = 0; }
        }
        var reducer = new SkyNoiseReducer(2, i => frames[i + 2], excluded, Settings());
        var result = reducer.Reduce(0);
        int p = (80 * Width + 117) * 3;
        Check(reducer.CreateReport().ReducedFrames == 1, "Sampling-boundary fixture did not align its neighbor.");
        Check(result.Data.AsSpan(p, 3).SequenceEqual(frames[2].Data.AsSpan(p, 3)), "Cubic support sampled across an excluded region.");
    }

    private static (double X, double Y) Position(int star, int frame)
    {
        double x = 35 + star % 4 * 55, y = 25 + star / 4 * 35;
        double angle = (frame - 2) * .003;
        return (128 + Math.Cos(angle) * (x - 128) - Math.Sin(angle) * (y - 96) + (frame - 2) * 1.7,
            96 + Math.Sin(angle) * (x - 128) + Math.Cos(angle) * (y - 96) + (frame - 2) * .4);
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2245", Justification = "Deterministic synthetic sensor noise for regression tests; no security use.")]
    internal static LinearImage Scene(int frame, bool noise, double sigma = 1.2, double trail = 0)
    {
        var image = new LinearImage(Width, Height);
        var random = new Random(983 + frame);
        for (int p = 0; p < Width * Height; p++)
        {
            for (int c = 0; c < 3; c++)
            {
                image.Data[p * 3 + c] = (p / Width >= 160 ? .18f : .04f) + (noise ? (float)((random.NextDouble() - .5) * .018) : 0);
            }
        }
        for (int star = 0; star < 16; star++)
        {
            var (sx, sy) = Position(star, frame);
            PaintStar(image, sx, sy, sigma, trail);
        }
        return image;
    }

    private static void PaintStar(LinearImage image, double sx, double sy, double sigma, double trail)
    {
        for (int y = (int)sy - 5; y <= (int)sy + 5; y++)
        {
            for (int x = (int)sx - 5 - (int)trail; x <= (int)sx + 5 + (int)trail; x++)
            {
                double profile = StarProfile(x - sx, y - sy, sigma, trail);
                for (int c = 0; c < 3; c++) { image.Data[(y * Width + x) * 3 + c] += (float)profile * (.3f - c * .1f); }
            }
        }
    }

    private static double StarProfile(double x, double y, double sigma, double trail)
    {
        double profile = 0;
        int samples = trail > 0 ? 17 : 1;
        for (int sample = 0; sample < samples; sample++)
        {
            double shift = samples > 1 ? trail * (sample / (double)(samples - 1) - .5) : 0;
            profile += Math.Exp(-(Math.Pow(x - shift, 2) + y * y) / (2 * sigma * sigma)) / samples;
        }
        return profile;
    }
}
