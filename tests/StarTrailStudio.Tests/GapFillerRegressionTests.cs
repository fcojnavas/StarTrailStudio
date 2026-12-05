using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class GapFillerRegressionTests
{
    public static Task Run()
    {
        foreach (int angle in new[]
        {
            0,
            7,
            17,
            33,
            47,
            73,
            89,
            113,
            151,
            173
        }

        )
        {
            var source = Ridge(angle, 2);
            var result = TrailGapFiller.Fill(source, 8);
            int center = (48 * 96 + 48) * 4;
            if (result.Pixels[center] <= source.Pixels[center] + 30)
            {
                System.IO.Directory.CreateDirectory("artifacts/gap-review");
                var codec = new StarTrailStudio.App.Services.WpfImageCodec();
                codec.Encode(source, $"artifacts/gap-review/test-{angle}-before.png");
                codec.Encode(result, $"artifacts/gap-review/test-{angle}-after.png");
                Console.WriteLine($"Center value {result.Pixels[center]}");
            }

            Check(result.Pixels[center] > source.Pixels[center] + 30, $"Oblique gap at {angle} degrees was not bridged.");
            double dx = Math.Cos(angle * Math.PI / 180), dy = Math.Sin(angle * Math.PI / 180);
            AssertProtectedPixels(source, result, dx, dy);
            var longGap = Ridge(angle, 9);
            var bounded = TrailGapFiller.Fill(longGap, 8);
            Check(bounded.Pixels[center] == longGap.Pixels[center], "A gap exceeding the radius was bridged.");
        }

        var parallel = Blank(96, 96);
        for (int y = 12; y < 84; y++)
        {
            foreach (int x in new[]
            {
                30,
                38
            }

            )
            {
                Set(parallel, x, y, 220);
            }
        }

        var filledParallel = TrailGapFiller.Fill(parallel, 12);
        Check(filledParallel.Pixels.SequenceEqual(parallel.Pixels), "Parallel uninterrupted trails were cross-linked.");
        var edge = Blank(96, 96);
        for (int y = 48; y < 96; y++)
        {
            for (int x = 0; x < 96; x++)
            {
                Set(edge, x, y, 180);
            }
        }

        Check(TrailGapFiller.Fill(edge, 24).Pixels.SequenceEqual(edge.Pixels), "A foreground edge was treated as a trail.");
        foreach (int size in new[]
        {
            1,
            4,
            8,
            13
        }

        )
        {
            var small = Blank(size, size);
            Check(TrailGapFiller.Fill(small, 24).Pixels.SequenceEqual(small.Pixels), "Small image border processing failed.");
        }

        return Task.CompletedTask;
    }

    private static PixelBuffer Ridge(int angle, double gapHalfWidth)
    {
        var result = Blank(96, 96);
        double dx = Math.Cos(angle * Math.PI / 180), dy = Math.Sin(angle * Math.PI / 180);
        for (int y = 0; y < 96; y++)
        {
            for (int x = 0; x < 96; x++)
            {
                double along = (x - 48) * dx + (y - 48) * dy;
                double normal = -(x - 48) * dy + (y - 48) * dx;
                if (Math.Abs(along) <= gapHalfWidth || Math.Abs(along) > 35)
                {
                    continue;
                }

                byte value = (byte)(12 + Math.Round(200 * Math.Exp(-normal * normal / 1.28)));
                Set(result, x, y, value);
            }
        }

        return result;
    }

    private static PixelBuffer Blank(int w, int h) => new(w, h, Enumerable.Range(0, w * h).SelectMany(_ => new byte[] { 12, 12, 12, 255 }).ToArray());
    private static void Set(PixelBuffer image, int x, int y, byte value)
    {
        int p = (y * image.Width + x) * 4;
        image.Pixels[p] = image.Pixels[p + 1] = image.Pixels[p + 2] = value;
    }

    private static void Check(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static void AssertProtectedPixels(PixelBuffer source, PixelBuffer result, double dx, double dy)
    {
        for (int y = 0; y < 96; y++)
        {
            for (int x = 0; x < 96; x++)
            {
                int p = (y * 96 + x) * 4;
                double normal = -(x - 48) * dy + (y - 48) * dx;
                if (Math.Abs(normal) > 3)
                {
                    Check(source.Pixels[p] == result.Pixels[p], "Gap filling thickened a trail or changed the background.");
                }

                Check(source.Pixels[p + 3] == result.Pixels[p + 3], "Gap filling changed alpha.");
            }
        }
    }
}
