using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class SkyMaskBoundaryTests
{
    public static void Run()
    {
        RasterMatchesPointContainment();
        DetailedLandscape();
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        try { AutomaticSkyMask.Detect(new LinearImage(64, 48), cancelled.Token); throw new InvalidOperationException("Sky detection ignored cancellation."); }
        catch (OperationCanceledException) { Check(cancelled.IsCancellationRequested, "Unexpected cancellation."); }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private static void RasterMatchesPointContainment()
    {
#pragma warning disable S2245 // Reproducible geometric fixtures; no security-sensitive use.
        var random = new Random(711);
#pragma warning restore S2245
        List<List<ImagePoint>> polygons =
        [
            [new(0, 0), new(1, 0), new(1, 1), new(0, 1)],
            [new(.5, 0), new(1, .5), new(.5, 1), new(0, .5)],
            [new(-.1, .5), new(.5, -.1), new(1.1, .5), new(.5, 1.1)],
            [new(0, 0), new(.3, 0), new(.3, 1), new(0, 1), new(0, 0), new(.7, 0), new(1, 0), new(1, 1), new(.7, 1), new(.7, 0), new(0, 0)]
        ];
        for (int i = 0; i < 80; i++) { polygons.Add(Enumerable.Range(0, random.Next(3, 25)).Select(_ => new ImagePoint(random.NextDouble() * 1.6 - .3, random.NextDouble() * 1.6 - .3)).ToList()); }
        foreach (var polygon in polygons)
        {
            foreach (int width in new[] { 31, 64 }) { CompareRaster(polygon, width, 37); }
        }
    }

    private static void CompareRaster(List<ImagePoint> polygon, int width, int height)
    {
        var pixels = SkyMaskRasterizer.Rasterize(new SkyMask { Polygon = polygon, Feather = 0 }, width, height);
        var expected = new float[pixels.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                expected[y * width + x] = Contains(polygon, (x + .5) / width, (y + .5) / height) ? 1 : 0;

            }
        }
        Check(pixels.SequenceEqual(expected), $"Scanline fill changed polygon coverage ({width}x{height}).");
    }

    private static bool Contains(List<ImagePoint> polygon, double x, double y)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            var a = polygon[i]; var b = polygon[j];
            if ((a.Y > y) != (b.Y > y) && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X) { inside = !inside; }
        }
        return inside;
    }

    private static void DetailedLandscape()
    {
        foreach (double gain in new[] { 1d, .000001 })
        {
            var image = Landscape(gain);
            var original = image.Data.ToArray();
            var mask = AutomaticSkyMask.Detect(image);
            var pixels = SkyMaskRasterizer.Rasterize(mask, image.Width, image.Height);
            Check(Numeric.NearlyEqual(mask.Feather, 0) && pixels.All(v => v is 0 or 1), "Automatic selection softened the edge.");
            Check(Numeric.NearlyEqual(pixels[99 * image.Width + 160], 1) && Numeric.NearlyEqual(pixels[100 * image.Width + 160], 0), "Selection stopped before the actual flat ground boundary.");
            Check(Numeric.NearlyEqual(pixels[50 * image.Width + 110], 0) && Numeric.NearlyEqual(pixels[75 * image.Width + 110], 1), "Selection did not follow an overhanging rock.");
            Check(Numeric.NearlyEqual(pixels[5 * image.Width + 60], 0) && Numeric.NearlyEqual(pixels[5 * image.Width + 55], 1) && Numeric.NearlyEqual(pixels[5 * image.Width + 68], 1), "Separate sky regions were joined through a foreground pillar.");
            Check(Enumerable.Range(0, 80).All(y => Numeric.NearlyEqual(pixels[y * image.Width + 35], 1)), "A dark sky gradient or isolated stars created a vertical selection gap.");
            Check(image.Data.SequenceEqual(original), "Detection changed original pixels.");
        }
    }

    private static LinearImage Landscape(double gain)
    {
        var image = new LinearImage(192, 144);
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++) { SetLandscapePixel(image, x, y, gain); }
        }
        return image;
    }

    private static void SetLandscapePixel(LinearImage image, int x, int y, double gain)
    {
        bool ground = IsLandscapeGround(x, y);
        double shade = 1 - .85 * Math.Exp(-Math.Pow((x - 35) / 8d, 2)) * Math.Exp(-y / 35d);
        int k = (y * image.Width + x) * 3;
        image.Data[k] = (float)(gain * (ground ? .12 : (.045 + y * .0001) * shade));
        image.Data[k + 1] = (float)(gain * (ground ? .07 : .065 * shade));
        image.Data[k + 2] = (float)(gain * (ground ? .025 : .09 * shade));
        if (!ground && y < 75 && (x * 19 + y * 11) % 307 == 0)
        {
            image.Data[k] = image.Data[k + 1] = image.Data[k + 2] = (float)gain;
        }
    }
    private static bool Between(int value, int start, int end) => value >= start && value < end;
    private static bool IsLandscapeGround(int x, int y) => y >= 100 || (Between(x, 80, 100) && y >= 45) || (Between(x, 100, 120) && Between(y, 45, 60)) || Between(x, 60, 64);
    public static void Review(string path, string directory)
    {
        Directory.CreateDirectory(directory);
        var codec = new WpfImageCodec();
        var image = codec.DecodeLinear(path, 1600);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var mask = AutomaticSkyMask.Detect(image);
        long detection = watch.ElapsedMilliseconds;
        watch.Restart();
        var coverage = SkyMaskRasterizer.Rasterize(mask, image.Width, image.Height);
        long raster = watch.ElapsedMilliseconds;
        var pixels = image.ToPixels();
        codec.Encode(pixels, Path.Combine(directory, "source.png"));
        var mono = new PixelBuffer(image.Width, image.Height, new byte[pixels.Pixels.Length]);
        for (int i = 0; i < coverage.Length; i++)
        {
            mono.Pixels[i * 4] = mono.Pixels[i * 4 + 1] = mono.Pixels[i * 4 + 2] = (byte)Math.Round(255 * coverage[i]);
            mono.Pixels[i * 4 + 3] = 255;
            double alpha = coverage[i] * .35;
            pixels.Pixels[i * 4] = (byte)(pixels.Pixels[i * 4] * (1 - alpha) + 255 * alpha);
            pixels.Pixels[i * 4 + 1] = (byte)(pixels.Pixels[i * 4 + 1] * (1 - alpha) + 175 * alpha);
            pixels.Pixels[i * 4 + 2] = (byte)(pixels.Pixels[i * 4 + 2] * (1 - alpha));
        }
        codec.Encode(mono, Path.Combine(directory, "mask.png"));
        codec.Encode(pixels, Path.Combine(directory, "overlay.png"));
        File.WriteAllText(Path.Combine(directory, "mask.json"), JsonSerializer.Serialize(mask));
        Console.WriteLine($"{image.Width}x{image.Height}; detect {detection} ms; raster {raster} ms; vertices {mask.Polygon.Count}; feather {mask.Feather}; fractional pixels {coverage.Count(v => v > 0 && v < 1)}");
    }
}
