using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class LightPollutionTests
{
    public static async Task Run()
    {
        var background = Scene();
        var settings = Settings();
        var correction = new LightPollutionCorrection(background, settings);
        var corrected = background.Copy();
        correction.Apply(corrected);
        int sky = 60 * background.Width + 80;
        Check(corrected.Luminance(sky) < background.Luminance(sky) * .6, "Background was not reduced.");
        Check(Math.Abs(corrected.Data[sky * 3] - corrected.Data[sky * 3 + 2]) < Math.Abs(background.Data[sky * 3] - background.Data[sky * 3 + 2]) * .4, "Color cast was not reduced.");
        int groundStart = 90 * background.Width * 3;
        Check(background.Data.AsSpan(groundStart).SequenceEqual(corrected.Data.AsSpan(groundStart)), "Protected foreground changed.");
        VerifyStars(background, corrected, correction);
        VerifyZeroAndCancellation(background, settings);
        VerifyAutomaticMask(background);
        VerifySkyDevelopment(background);
        VerifyAdaptiveBackground();
        settings.SkyExposure = .7;
        settings.Mask.Feather = .04;
        await VerifyPersistenceAndRendering(background, settings);
    }

    private static void VerifyAdaptiveBackground()
    {
        foreach (bool invertedGradient in new[] { false, true })
        {
            const int horizon = 88;
            var image = AdaptiveScene(invertedGradient, horizon);
            var settings = Settings();
            settings.Strength = 100;
            settings.Mask.Polygon = [new(0, 0), new(1, 0), new(1, horizon / 128d), new(0, horizon / 128d)];
            settings.Mask.Feather = .1;
            var result = image.Copy();
            new LightPollutionCorrection(image, settings).Apply(result);
            int edge = (horizon - 1) * image.Width + 96, top = 10 * image.Width + 96;
            float edgeReduction = image.Luminance(edge) - result.Luminance(edge);
            float topReduction = image.Luminance(top) - result.Luminance(top);
            Check(invertedGradient ? topReduction > edgeReduction : edgeReduction > topReduction, "Reduction did not follow the measured vertical glow.");
            Check(Math.Abs(result.Luminance(edge) - result.Luminance(top)) < .002, "A glow band was left immediately above the skyline.");
            int left = 40 * image.Width + 20, right = 40 * image.Width + 170;
            Check(image.Luminance(right) - result.Luminance(right) > image.Luminance(left) - result.Luminance(left), "Reduction ignored lateral light pollution.");
            Check(Math.Abs(result.Luminance(left) - result.Luminance(right)) < .002, "Lateral background was not flattened.");
            int ground = horizon * image.Width * 3;
            Check(image.Data.AsSpan(ground).SequenceEqual(result.Data.AsSpan(ground)), "Adaptive reduction changed the ground at the skyline.");
        }
    }

    private static LinearImage AdaptiveScene(bool invertedGradient, int horizon)
    {
        var image = new LinearImage(192, 128);
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                float glow = .015f + (invertedGradient ? horizon - y : y) * .0007f + x * .0002f;
                for (int c = 0; c < 3; c++) { image.Data[(y * image.Width + x) * 3 + c] = y < horizon ? glow * (1.4f - .3f * c) : .3f; }
            }
        }
        return image;
    }

    private static void VerifySkyDevelopment(LinearImage image)
    {
        var settings = Settings();
        settings.Strength = 0;
        settings.SkyExposure = 1;
        settings.Mask.Feather = .1;
        var result = image.Copy();
        new LightPollutionCorrection(image, settings).Apply(result);
        int sky = (30 * image.Width + 80) * 3;
        Check(Math.Abs(result.Data[sky] - image.Data[sky] * 2) < 1e-7, "One EV must double sky signal even with zero reduction.");
        int horizon = (83 * image.Width + 80) * 3;
        Check(result.Data[horizon] > image.Data[horizon] && result.Data[horizon] < image.Data[horizon] * 2, "Sky transition must blend gain progressively.");
        int ground = 90 * image.Width * 3;
        Check(image.Data.AsSpan(ground).SequenceEqual(result.Data.AsSpan(ground)), "Sky gain changed protected ground.");
        settings.SkyExposure = -1;
        new LightPollutionCorrection(image, settings).Apply(result);
        Check(Math.Abs(result.Data[sky] - image.Data[sky]) < 1e-7, "Negative sky gain must preserve linear exposure arithmetic.");
        foreach (double invalid in new[] { double.NaN, double.PositiveInfinity, 6d, -6d })
        {
            settings.SkyExposure = invalid;
            bool rejected = false;
            try { _ = new LightPollutionCorrection(image, settings); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid sky exposure was accepted.");
        }
    }

    private static void VerifyStars(LinearImage background, LinearImage corrected, LightPollutionCorrection correction)
    {
        var stars = background.Copy();
        for (int y = 20; y < 75; y++)
        {
            for (int x = 20; x < 170; x++)
            {
                double radius = Math.Pow(x - 96, 2) + Math.Pow(y - 48, 2);
                float signal = (float)(.3 * Math.Exp(-radius / 4));
                signal += y == 60 && x > 40 && x < 150 ? .15f : 0;
                for (int c = 0; c < 3; c++)
                {
                    stars.Data[(y * stars.Width + x) * 3 + c] += signal * (1 - c * .2f);
                }
            }
        }
        var before = stars.Copy();
        correction.Apply(stars);
        for (int i = 0; i < stars.Data.Length; i++)
        {
            Check(Math.Abs((stars.Data[i] - corrected.Data[i]) - (before.Data[i] - background.Data[i])) < 1e-7, "Stellar signal, color or trail profile was attenuated.");
        }
        var fitted = before.Copy();
        new LightPollutionCorrection(before, Settings()).Apply(fitted);
        Check(Math.Abs(fitted.Data[(48 * stars.Width + 96) * 3] - stars.Data[(48 * stars.Width + 96) * 3]) < .002, "Bright stars contaminated the background estimate.");
    }

    private static void VerifyZeroAndCancellation(LinearImage image, LightPollutionSettings settings)
    {
        settings.Strength = 0;
        var unchanged = image.Copy();
        new LightPollutionCorrection(image, settings).Apply(unchanged);
        Check(image.Data.SequenceEqual(unchanged.Data), "Zero strength must preserve every sample.");
        settings.Strength = 80;
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        try
        {
            new LightPollutionCorrection(image, settings).Apply(unchanged, cancellation.Token);
            throw new InvalidOperationException("Cancellation was ignored.");
        }
        catch (OperationCanceledException)
        {
            Check(image.Data.SequenceEqual(unchanged.Data), "Cancelled operation changed input.");
        }
    }

    private static void VerifyAutomaticMask(LinearImage image)
    {
        var mask = SkyMaskRasterizer.Rasterize(AutomaticSkyMask.Detect(image), image.Width, image.Height);
        Check(mask[20 * image.Width + 96] > .99, "Automatic mask missed the sky.");
        Check(mask[100 * image.Width + 96] < .001, "Automatic mask included foreground.");
    }

    private static async Task VerifyPersistenceAndRendering(LinearImage image, LightPollutionSettings settings)
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-pollution-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new ProjectDocumentStore();
            var document = new ProjectDocument();
            Check(!document.Advanced.LightPollution.Enabled && !document.Timelapse.Processing.LightPollution.Enabled, "New projects must leave correction disabled.");
            document.Advanced.LightPollution = settings;
            document.Timelapse.Processing.LightPollution = settings;
            string project = Path.Combine(directory, "test.stproj");
            await store.SaveAsync(document, project);
            var loaded = await store.LoadAsync(project);
            Check(loaded.Timelapse.Processing.LightPollution.Enabled && loaded.Advanced.LightPollution.Mask.Polygon.Count == 4, "Correction settings or mask did not survive persistence.");
            Check(Numeric.NearlyEqual(loaded.Advanced.LightPollution.SkyExposure, .7) && Numeric.NearlyEqual(loaded.Timelapse.Processing.LightPollution.Mask.Feather, .04), "Sky gain or transition was lost on save.");
            VerifyRendering(image, directory, loaded);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static void VerifyRendering(LinearImage image, string directory, ProjectDocument document)
    {
        var codec = new WpfImageCodec();
        string path = Path.Combine(directory, "source.tiff");
        codec.EncodeLinear(image, path);
        var sourceBytes = File.ReadAllBytes(path);
        var reference = codec.DecodeLinear(path);
        var expected = reference.Copy();
        new LightPollutionCorrection(reference, document.Advanced.LightPollution).Apply(expected);
        string[] paths = [path, path, path];
        foreach (var mode in Enum.GetValues<TimelapseMode>())
        {
            var frames = new FramePipeline(codec, paths, null, new(false, null, 30), CancellationToken.None);
            var renderer = new SequenceRenderer(frames, document.Advanced, new(), CancellationToken.None);
            var video = new TimelapseSettings { Mode = mode, Reverse = true, Height = 0, Window = 2 };
            int[] indices = video.Select(paths.Length);
            renderer.Analyze(indices, video);
            for (int i = 0; i < indices.Length; i++)
            {
                var actual = renderer.Render(indices, i, video);
                Check(expected.Data.SequenceEqual(actual.Data), "Repeated correction or inconsistent video modes.");
            }
            Check(renderer.Render(indices, 2, video, true).Data.SequenceEqual(expected.Data), "Still stack differs from video correction.");
        }
        var output = Path.Combine(directory, "export");
        document.Timelapse.Height = 0;
        var request = new TimelapseExportRequest(paths, null, document, [0, 1, 2], "tiff", output);
        new TimelapseExportService(codec, request, new Progress<TimelapseProgress>(), CancellationToken.None).Run();
        var exported = codec.DecodeLinear(Path.Combine(output, "000000.tiff"));
        Check(exported.Data.Zip(expected.Data).All(p => Math.Abs(p.First - p.Second) < .0001), "Normal-mode export skipped the correction.");
        Check(sourceBytes.SequenceEqual(File.ReadAllBytes(path)), "Original file was modified.");
    }

    private static LightPollutionSettings Settings() => new()
    {
        Enabled = true,
        Strength = 80,
        Mask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .68), new(0, .68)], Feather = .02 }
    };

    private static LinearImage Scene()
    {
        var image = new LinearImage(192, 128);
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                for (int c = 0; c < 3; c++)
                {
                    image.Data[(y * image.Width + x) * 3 + c] = y < 90 ? (.02f + y * .0004f) * (1.5f - .4f * c) : .2f;
                }
            }
        }
        return image;
    }

    public static void Review(string path, string output)
    {
        Directory.CreateDirectory(output);
        var codec = new WpfImageCodec();
        var image = codec.DecodeLinear(path, 1200);
        var settings = new LightPollutionSettings { Enabled = true, Mask = AutomaticSkyMask.Detect(image) };
        var after = image.Copy();
        new LightPollutionCorrection(image, settings).Apply(after);
        codec.Encode(image.ToPixels(), Path.Combine(output, "before.jpg"));
        codec.Encode(after.ToPixels(), Path.Combine(output, "after.jpg"));
        var pixels = image.ToPixels();
        var mask = SkyMaskRasterizer.Rasterize(settings.Mask, image.Width, image.Height);
        for (int i = 0; i < mask.Length; i++)
        {
            pixels.Pixels[i * 4 + 1] = (byte)(pixels.Pixels[i * 4 + 1] * (1 - mask[i] * .4) + 150 * mask[i] * .4);
        }
        codec.Encode(pixels, Path.Combine(output, "mask.jpg"));
        Console.WriteLine($"Light pollution review: {output}");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
