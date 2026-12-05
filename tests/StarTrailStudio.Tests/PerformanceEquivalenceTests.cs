using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class PerformanceEquivalenceTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Performance equivalence: byte transfer and resampling preserve exact samples", Images),
        ("Performance equivalence: development and private blending preserve exact samples", Development),
        ("Performance equivalence: active-edge masks preserve boundaries, brushes and feathering", Masks)
    ];

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private static void Exact(float[] actual, float[] expected, string operation)
    {
        Check(actual.Length == expected.Length, operation + " changed sample count.");
        for (int i = 0; i < actual.Length; i++)
        {
            Check(BitConverter.SingleToInt32Bits(actual[i]) == BitConverter.SingleToInt32Bits(expected[i]), operation + " differs at sample " + i);
        }
    }

    private static Task Images()
    {
        var bytes = new byte[256 * 4];
        for (int i = 0; i < 256; i++) { bytes[i * 4] = (byte)i; bytes[i * 4 + 1] = (byte)(255 - i); bytes[i * 4 + 2] = (byte)((i + 127) % 256); bytes[i * 4 + 3] = (byte)i; }
        var pixels = new PixelBuffer(256, 1, bytes);
        var converted = LinearImage.FromPixels(pixels);
        for (int i = 0; i < 256; i++)
        {
            for (int c = 0; c < 3; c++) { Check(BitConverter.SingleToInt32Bits(converted.Data[i * 3 + c]) == BitConverter.SingleToInt32Bits(LinearImage.ToLinear(bytes[i * 4 + 2 - c] / 255d)), "Byte transfer changed a discrete level."); }
        }
        foreach (var size in new[] { (1, 1), (1, 7), (9, 1), (17, 13), (640, 480) })
        {
            var source = Fixture(size.Item1, size.Item2);
            foreach (var crop in new[] { new ImageRegion(), new ImageRegion { X = .13, Y = .07, Width = .83, Height = .69 } })
            {
                Exact(source.Resample(37, 29, crop.X, crop.Y, crop.Width, crop.Height).Data, ReferenceResample(source, 37, 29, crop).Data, "Resampling");
            }
        }
        return Task.CompletedTask;
    }

    private static LinearImage ReferenceResample(LinearImage source, int width, int height, ImageRegion crop)
    {
        var result = new LinearImage(width, height);
        for (int v = 0; v < height; v++)
        {
            for (int u = 0; u < width; u++)
            {
                double sx = Math.Clamp((crop.X + (u + .5) / width * crop.Width) * source.Width - .5, 0, source.Width - 1);
                double sy = Math.Clamp((crop.Y + (v + .5) / height * crop.Height) * source.Height - .5, 0, source.Height - 1);
                int ix = (int)sx, iy = (int)sy;
                float fx = (float)(sx - ix), fy = (float)(sy - iy);
                for (int c = 0; c < 3; c++)
                {
                    float a = source.Data[(iy * source.Width + ix) * 3 + c], b = source.Data[(iy * source.Width + Math.Min(ix + 1, source.Width - 1)) * 3 + c];
                    float d = source.Data[(Math.Min(iy + 1, source.Height - 1) * source.Width + ix) * 3 + c], e = source.Data[(Math.Min(iy + 1, source.Height - 1) * source.Width + Math.Min(ix + 1, source.Width - 1)) * 3 + c];
                    result.Data[(v * width + u) * 3 + c] = (a + (b - a) * fx) * (1 - fy) + (d + (e - d) * fx) * fy;
                }
            }
        }
        return result;
    }

    private static Task Development()
    {
        var source = Fixture(513, 517);
        var originals = (float[])source.Data.Clone();
        foreach (var settings in DevelopmentSettings())
        {
            Exact(BasicDevelop.Apply(source, settings).Data, PerformanceDevelopReference.Apply(source, settings).Data, "Development");
        }
        var mask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .57), new(0, .62)], Feather = .017 };
        foreach (var layers in new[] { new DevelopLayers { Sky = new DevelopSettings { Exposure = .5 } }, new DevelopLayers { Ground = new DevelopSettings { Shadows = 27 } }, new DevelopLayers { Full = new DevelopSettings { Exposure = -.3 }, Sky = new DevelopSettings { Vibrance = 16 }, Ground = new DevelopSettings { Exposure = .7 } } })
        {
            CheckRegionalBlend(source, layers, mask);
        }
        Exact(source.Data, originals, "Immutable development source");
        return Task.CompletedTask;
    }

    private static IEnumerable<DevelopSettings> DevelopmentSettings() =>
    [
        new(), new() { Exposure = -5 }, new() { Exposure = 5, Contrast = -100 },
        new() { Profile = DevelopProfile.Color, Contrast = 42, Highlights = -38, Shadows = 54, Whites = -21, Blacks = 18, Saturation = 17, Vibrance = -12, Temperature = 35, Tint = -8 },
        new() { WhiteBalance = WhiteBalancePreset.Auto, Texture = 17, Clarity = -22, Dehaze = 6 },
        new() { KelvinTemperature = 4200, Profile = DevelopProfile.Monochrome, Contrast = -15 },
        new() { WhiteBalance = WhiteBalancePreset.Custom, RedBalance = 1.31, BlueBalance = .72, Tint = 19 },
        new() { WhiteBalance = WhiteBalancePreset.Cloudy, BlackAndWhite = true, Shadows = -100, Highlights = 100 }
    ];

    private static void CheckRegionalBlend(LinearImage source, DevelopLayers settings, SkyMask mask)
    {
        var full = PerformanceDevelopReference.Apply(source, settings.Full);
        var sky = settings.Sky.IsNeutral ? full : PerformanceDevelopReference.Apply(full, settings.Sky);
        var ground = settings.Ground.IsNeutral ? full : PerformanceDevelopReference.Apply(full, settings.Ground);
        var weights = PerformanceMaskReference.Rasterize(mask, source.Width, source.Height);
        var expected = new float[source.Data.Length];
        for (int i = 0; i < expected.Length; i++) { expected[i] = sky.Data[i] * weights[i / 3] + ground.Data[i] * (1 - weights[i / 3]); }
        Exact(RegionalDevelop.Apply(source, settings, mask).Data, expected, "Regional blending");
    }

    private static Task Masks()
    {
        foreach (var size in new[] { (97, 83), (1024, 641) })
        {
            foreach (var mask in MaskFixtures(size.Item2))
            {
                Exact(SkyMaskRasterizer.Rasterize(mask, size.Item1, size.Item2), PerformanceMaskReference.Rasterize(mask, size.Item1, size.Item2), "Active-edge coverage");
            }
        }
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        try { SkyMaskRasterizer.Rasterize(MaskFixtures(83).First(), 97, 83, canceled.Token); throw new InvalidOperationException("Mask cancellation was ignored."); }
        catch (OperationCanceledException) { Check(canceled.IsCancellationRequested, "Unexpected mask cancellation."); }
        return Task.CompletedTask;
    }

    private static IEnumerable<SkyMask> MaskFixtures(int height)
    {
        var jagged = new List<ImagePoint> { new(0, 0), new(1, 0) };
        for (int i = 200; i >= 0; i--) { jagged.Add(new(i / 200d, .6 + Math.Sin(i * .73) * .17)); }
        jagged.Add(jagged[0]);
        jagged.AddRange(new ImagePoint[] { new(.3, .2), new(.4, .2), new(.4, .3), new(.3, .3), new(.3, .2), jagged[0] });
        var crossings = Enumerable.Range(0, 100).Select(i => new ImagePoint((i % 7 - 1) / 5d, ((i * 17) % height + .5) / height)).ToList();
        foreach (var polygon in new[] { jagged, crossings })
        {
            foreach (double feather in new[] { 0, .003, .025 })
            {
                yield return new SkyMask { Polygon = polygon, Feather = feather, Inverted = feather > .01, Strokes = [new([new(.1, .2), new(.7, .6)], .025, false), new([new(.55, .3), new(.65, .8)], .013, true)] };
            }
        }
    }

    private static LinearImage Fixture(int width, int height)
    {
        var image = new LinearImage(width, height);
        for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = (float)(((i * 7919L) % 20003) / 13000d - .02); }
        return image;
    }
}
