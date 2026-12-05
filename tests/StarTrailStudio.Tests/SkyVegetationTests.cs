using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class SkyVegetationTests
{
    private const int Width = 193, Height = 145;
    private static readonly bool[] Vegetation = CreateVegetation();

    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
        [("Automatic sky masks protect vegetation and preserve enclosed sky", () => { SkyMaskBoundaryTests.Run(); Run(); SmoothDarkSky(); return Task.CompletedTask; })];

    private static void Run()
    {
        foreach (double gain in new[] { 1d, .000001 })
        {
            var image = Scene(gain);
            var original = image.Data.ToArray();
            var mask = AutomaticSkyMask.Detect(image);
            var coverage = SkyMaskRasterizer.Rasterize(mask, Width, Height);
            int missed = Enumerable.Range(0, coverage.Length).Count(p => Vegetation[p] && coverage[p] > .001);
            int lost = Enumerable.Range(0, 115 * Width).Count(p => !Vegetation[p] && coverage[p] < .999);
            Console.WriteLine($"Vegetation gain={gain}: selected {missed}/{Vegetation.Count(v => v)} foreground pixels; lost {lost} sky pixels.");
            if (missed > 0) { Console.WriteLine(string.Join("; ", Enumerable.Range(0, coverage.Length).Where(p => Vegetation[p] && coverage[p] > .001).Take(20).Select(p => $"{p % Width},{p / Width}"))); }
            Check(missed == 0, "Sky mask includes branches, leaves or ground.");
            Check(lost == 0, "Sky mask excludes clear sky, stars or enclosed gaps between branches.");
            Check(image.Data.SequenceEqual(original), "Sky detection changed the original.");
            Check(mask.Feather == 0, "Automatic vegetation mask must retain a hard boundary.");
        }
    }

    private static bool[] CreateVegetation()
    {
        var pixels = new bool[Width * Height];
        (int X, int Y, int Width, int Height)[] shapes =
        [
            (0, 115, Width, 30), // ground
            (0, 0, 12, 50), // upper/side foliage detached from ground
            (0, 45, 72, 1), (45, 45, 1, 33), // one-pixel horizontal and vertical twigs
            (100, 35, 11, 8), // detached leaf
            (25, 90, 70, 3), // moderate-contrast twig wider than the median filter
            (125, 50, 26, 1), (125, 75, 26, 1), (125, 50, 1, 26), (150, 50, 1, 26) // enclosed sky
        ];
        foreach (var shape in shapes)
        {
            for (int y = shape.Y; y < shape.Y + shape.Height; y++) { Array.Fill(pixels, true, y * Width + shape.X, shape.Width); }
        }
        for (int x = 70; x < 98; x++) { pixels[(x - 20) * Width + x] = true; } // diagonal, corner-connected twig
        return pixels;
    }

    private static LinearImage Scene(double gain)
    {
        var image = new LinearImage(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++) { Paint(image, x, y, gain); }
        }
        return image;
    }

    private static void Paint(LinearImage image, int x, int y, double gain)
    {
        int p = y * Width + x, k = p * 3;
        double level = Vegetation[p] ? VegetationLevel(y) : .08 + y * .0002;
        image.Data[k] = image.Data[k + 1] = image.Data[k + 2] = (float)(gain * level);
        if (Vegetation[p] && x < 20) { PaintColor(image, k, gain, .10, .055, .015); }
        if (!Vegetation[p] && (x * 19 + y * 11) % 307 == 0) { PaintColor(image, k, gain, 1, .7, .4); }
        PaintDefects(image, x, y, gain);
    }

    private static double VegetationLevel(int y) => y is >= 90 and < 93 ? .035 : .007;

    private static void PaintDefects(LinearImage image, int x, int y, double gain)
    {
        int k = (y * Width + x) * 3;
        // A sky-colored patch inside the ground must not become a canopy opening.
        if (x >= 80 && x < 85 && y >= 130 && y < 135) { PaintColor(image, k, gain, .1, .1, .1); }
        // An isolated dark sensor defect is not a leaf.
        if (x == 170 && y == 30) { PaintColor(image, k, gain, 0, 0, 0); }
    }

    private static void PaintColor(LinearImage image, int k, double gain, double red, double green, double blue)
    {
        image.Data[k] = (float)(gain * red);
        image.Data[k + 1] = (float)(gain * green);
        image.Data[k + 2] = (float)(gain * blue);
    }

    private static void SmoothDarkSky()
    {
        var image = new LinearImage(Width, Height);
        for (int y = 0; y < Height; y++)
        {
            double shade = .12 + .88 * (1 - Math.Exp(-Math.Pow((y - 70d) / 25, 2)));
            for (int x = 0; x < Width; x++)
            {
                float level = (float)((.04 + .08 * x / Width) * shade);
                int p = (y * Width + x) * 3;
                image.Data[p] = image.Data[p + 1] = image.Data[p + 2] = level;
            }
        }
        var coverage = SkyMaskRasterizer.Rasterize(AutomaticSkyMask.Detect(image), Width, Height);
        Check(coverage.All(value => value >= .999), "Smooth dark sky was mistaken for vegetation.");
    }
    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
