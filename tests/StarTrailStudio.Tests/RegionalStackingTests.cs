using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class RegionalStackingTests
{
    internal static LinearImage[] Fixtures()
    {
        return Enumerable.Range(0, 10).Select(f =>
        {
            var image = new LinearImage(3, 1);
            for (int p = 0; p < 3; p++)
            {
                image.Data[p * 3] = .12f + f * .001f;
                image.Data[p * 3 + 1] = f == 0 ? .42f : .05f + f * .001f;
                image.Data[p * 3 + 2] = .031234567f + f * .002f;
            }
            if (f == 9) { for (int k = 0; k < image.Data.Length; k++) { image.Data[k] += 1; } }
            return image;
        }).ToArray();
    }

    public static Task Numerics()
    {
        var images = Fixtures();
        var originals = images.Select(i => i.Data.ToArray()).ToArray();
        var reference = new LinearImage(3, 1);
        Array.Fill(reference.Data, .23456789f);
        float[] mask = [1, 0, .35f];
        foreach (var sky in Enum.GetValues<GroundStackingMethod>())
        {
            foreach (var ground in Enum.GetValues<GroundStackingMethod>()) { CheckCombination(images, reference, mask, sky, ground); }
            var whole = LinearStacker.Stack(images.Length, i => images[i], null, new LinearStackingOptions(false, sky, sky, reference));
            Near(whole, Expected(images, reference, sky), "Same methods without a mask");
        }
        CheckReferenceEffects(images, reference, mask);
        CheckConstraints(images);
        if (!images.Select((image, i) => image.Data.SequenceEqual(originals[i])).All(v => v)) { throw new InvalidOperationException("Regional stacking modified inputs."); }
        if (reference.Data.Any(v => Math.Abs(v - .23456789f) > 1e-8)) { throw new InvalidOperationException("Reference image was modified."); }
        Console.WriteLine("PASS: 16 regional combinations, known float RGB, luminance rejection/minimum, soft-mask blend, unchanged sources, exact reference regions, same-method whole-image processing and cancellation.");
        RegionalStackingResourceTests.Run();
        return Task.CompletedTask;
    }

    private static void CheckCombination(LinearImage[] images, LinearImage reference, float[] mask, GroundStackingMethod sky, GroundStackingMethod ground)
    {
        float[]? finalProgress = null;
        var actual = LinearStacker.Stack(images.Length, i => images[i], mask, new LinearStackingOptions(false, ground, sky, reference), progress: (_, image) => finalProgress = image.Data.ToArray());
        var expectedSky = Expected(images, reference, sky);
        var expectedGround = Expected(images, reference, ground);
        for (int k = 0; k < expectedSky.Data.Length; k++) { expectedSky.Data[k] = expectedSky.Data[k] * mask[k / 3] + expectedGround.Data[k] * (1 - mask[k / 3]); }
        Near(actual, expectedSky, sky + "/" + ground);
        if (finalProgress is null || !finalProgress.SequenceEqual(actual.Data)) { throw new InvalidOperationException("Final progress differs from the composed result."); }
    }

    private static LinearImage Expected(LinearImage[] images, LinearImage reference, GroundStackingMethod method)
    {
        if (method == GroundStackingMethod.SingleFrame) { return reference.Copy(); }
        var output = new LinearImage(reference.Width, reference.Height);
        for (int p = 0; p < reference.Width * reference.Height; p++)
        {
            var accepted = images;
            if (method == GroundStackingMethod.RejectionMean) { accepted = Accepted(images, p); }
            if (method == GroundStackingMethod.Darken) { accepted = [images.MinBy(i => i.Luminance(p))!]; }
            for (int c = 0; c < 3; c++)
            {
                int k = p * 3 + c;
                output.Data[k] = method == GroundStackingMethod.Lighten ? images.Max(i => i.Data[k]) : accepted.Average(i => i.Data[k]);
            }
        }
        return output;
    }

    private static LinearImage[] Accepted(LinearImage[] images, int pixel)
    {
        double mean = images.Average(i => (double)i.Luminance(pixel));
        double variance = images.Sum(i => Math.Pow(i.Luminance(pixel) - mean, 2)) / (images.Length - 1);
        return images.Where(i => Math.Abs(i.Luminance(pixel) - mean) <= Math.Max(.0001, 1.5 * Math.Sqrt(variance))).ToArray();
    }

    private static void CheckReferenceEffects(LinearImage[] images, LinearImage reference, float[] mask)
    {
        var options = new LinearStackingOptions(true, GroundStackingMethod.SingleFrame, GroundStackingMethod.Lighten, reference);
        var actual = LinearStacker.Stack(images.Length, i => images[i], mask, options, _ => .4);
        for (int c = 0; c < 3; c++) { if (Math.Abs(actual.Data[3 + c] - reference.Data[3 + c]) > 1e-8) { throw new InvalidOperationException("Improved stacking/comet changed a reference-only ground pixel."); } }
        var skyReference = LinearStacker.Stack(images.Length, i => images[i], mask, new LinearStackingOptions(false, GroundStackingMethod.Lighten, GroundStackingMethod.SingleFrame, reference), _ => .1);
        for (int c = 0; c < 3; c++) { if (Math.Abs(skyReference.Data[c] - reference.Data[c]) > 1e-8) { throw new InvalidOperationException("Comet changed a reference-only sky pixel."); } }
    }

    private static void CheckConstraints(LinearImage[] images)
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        try { LinearStacker.Stack(images.Length, i => images[i], null, new LinearStackingOptions(false, GroundStackingMethod.Darken, GroundStackingMethod.Darken), token: cancellation.Token); throw new InvalidOperationException("Cancellation was ignored."); }
        catch (OperationCanceledException) { /* Expected before any processing. */ }
        try { LinearStacker.Stack(images.Length, i => images[i], null, new LinearStackingOptions(false, GroundStackingMethod.Darken, GroundStackingMethod.SingleFrame)); throw new InvalidOperationException("Different methods were accepted without a mask."); }
        catch (InvalidOperationException ex) when (ex.Message.Contains("mask", StringComparison.Ordinal)) { /* Explicit separation is required. */ }
    }

    internal static void Near(LinearImage actual, LinearImage expected, string context)
    {
        if (actual.Width != expected.Width || actual.Height != expected.Height) { throw new InvalidOperationException(context + ": dimensions differ."); }
        for (int k = 0; k < actual.Data.Length; k++) { if (Math.Abs(actual.Data[k] - expected.Data[k]) > 1e-6) { throw new InvalidOperationException($"{context}: sample {k}, expected {expected.Data[k]}, actual {actual.Data[k]}."); } }
    }
}
