using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class AutoToneTests
{
    public static void Run()
    {
        foreach (double scale in new[] { .12, 1d, 4d }) { Gradient(scale); }
        Gradient(1, .12);
        SparseHighlights();
        Flat(0);
        Flat(.03f);
        Flat(2);
    }

    private static void Gradient(double scale, double floor = .002)
    {
        var source = new LinearImage(1000, 1);
        for (int p = 0; p < 1000; p++)
        {
            float value = (float)(scale * (floor + (1 - floor) * Math.Pow(p / 999d, 2)));
            for (int c = 0; c < 3; c++) { source.Data[p * 3 + c] = value; }
        }
        var original = source.Data.ToArray();
        var settings = new DevelopSettings { Saturation = 12, Vibrance = 8, Texture = 10, Tint = 3 };
        BasicDevelop.AutoTone(source, settings);
        settings.Validate();
        Check(Numeric.NearlyEqual(settings.Saturation, 12) && Numeric.NearlyEqual(settings.Vibrance, 8) && Numeric.NearlyEqual(settings.Texture, 10) && Numeric.NearlyEqual(settings.Tint, 3),
            "Auto tone must preserve color and detail settings.");
        Check(new[] { settings.Contrast, settings.Highlights, settings.Shadows, settings.Whites, settings.Blacks }.Count(v => Math.Abs(v) > 1) >= 2,
            "Auto tone must use several tonal controls.");
        string first = JsonSerializer.Serialize(settings);
        BasicDevelop.AutoTone(source, settings);
        Check(JsonSerializer.Serialize(settings) == first, "Auto tone must be deterministic and idempotent.");
        // Evaluate the actual processing pipeline, isolating tone from local detail and color.
        settings.Texture = settings.Tint = settings.Saturation = settings.Vibrance = 0;
        var result = BasicDevelop.Apply(source, settings);
        Check(result.Data.All(v => float.IsFinite(v) && v >= 0), "Auto tone produced invalid pixels.");
        Check(result.Luminance(990) < 1.1 && result.Luminance(500) is > .1f and < .3f,
            "Auto tone must place midtones and protect the upper percentile.");
        Check(Enumerable.Range(1, 999).All(p => result.Luminance(p) >= result.Luminance(p - 1)), "Automatic tone curve must remain monotonic.");
        var old = BasicDevelop.Apply(source, new() { Exposure = Math.Clamp(Math.Min(
            Math.Log2(.18 / source.Luminance(500)), Math.Log2(.95 / source.Luminance(989))), -5, 5) });
        Check(ToneError(result) < ToneError(old), "Multiple controls must improve the tonal distribution over exposure alone.");
        Check(source.Data.SequenceEqual(original), "Auto tone modified its source.");
        Console.WriteLine($"Auto tone {scale}: EV={settings.Exposure:F2}, contrast={settings.Contrast:F1}, highlights={settings.Highlights:F1}, shadows={settings.Shadows:F1}, whites={settings.Whites:F1}, blacks={settings.Blacks:F1}; error {ToneError(old):F3} -> {ToneError(result):F3}");
    }

    private static void SparseHighlights()
    {
        var source = new LinearImage(1000, 1);
        source.Data[^1] = source.Data[^2] = source.Data[^3] = 4;
        var settings = new DevelopSettings();
        BasicDevelop.AutoTone(source, settings);
        Check(settings.IsNeutral, "Isolated stars on black must not trigger a large exposure increase.");
        var result = BasicDevelop.Apply(source, settings);
        Check(result.Data.SequenceEqual(source.Data), "An empty tonal distribution must preserve black and isolated highlights.");
    }

    private static double ToneError(LinearImage image)
    {
        int[] positions = [10, 50, 250, 500, 750, 950, 990];
        double[] targets = [.005, .025, .08, .18, .4, .7, .95];
        return positions.Select((p, i) => Math.Pow(Math.Log2(Math.Max(.001, image.Luminance(p)) / targets[i]), 2)).Sum();
    }

    private static void Flat(float value)
    {
        var source = new LinearImage(8, 8);
        Array.Fill(source.Data, value);
        var settings = new DevelopSettings { Exposure = 3, Contrast = 20, Shadows = 30, Highlights = -40, Whites = 50, Blacks = 20 };
        BasicDevelop.AutoTone(source, settings);
        Check(new[] { settings.Contrast, settings.Highlights, settings.Shadows, settings.Whites, settings.Blacks }.All(v => Math.Abs(v) < 1e-10),
            "Flat fields must not acquire artificial contrast.");
        var result = BasicDevelop.Apply(source, settings);
        Check(result.Data.All(v => float.IsFinite(v) && v >= 0), "Flat-field auto tone produced invalid pixels.");
        double target = value <= 1e-8 ? 0 : .18;
        Check(Math.Abs(result.Data[0] - target) < 1e-6, "Flat-field auto tone has an incorrect exposure.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
