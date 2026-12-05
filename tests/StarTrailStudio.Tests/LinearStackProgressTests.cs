using System.Diagnostics;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class LinearStackProgressTests
{
    public static void Run()
    {
        foreach (bool improved in new[] { false, true }) { CheckProgress(improved); }
        CheckCancellation();
        CompareCost();
    }

    private static void CheckProgress(bool improved)
    {
        var images = Enumerable.Range(0, 4).Select(f =>
        {
            var image = new LinearImage(5, 3);
            for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = .01f * (i % 7 + 1) + (i / 3 == f ? .25f : 0); }
            return image;
        }).ToArray();
        var originals = images.Select(image => image.Data.ToArray()).ToArray();
        var mask = Enumerable.Range(0, 15).Select(i => i % 3 / 2f).ToArray();
        int reads = 0;
        LinearImage Read(int i) { reads++; return images[i]; }
        double Weight(int i) => .5 + i / 8d;
        var expected = LinearStacker.Stack(images.Length, Read, mask, improved, Weight);
        int baselineReads = reads;
        reads = 0;
        var previews = new List<float[]>();
        var completed = new List<int>();
        var actual = LinearStacker.Stack(images.Length, Read, mask, improved, Weight, progress: (count, preview) =>
        {
            completed.Add(count);
            previews.Add(preview.Data.ToArray());
        });
        Check(completed.SequenceEqual([1, 2, 3, 4]), "Progress did not report each accumulated frame in order.");
        Check(expected.Data.SequenceEqual(actual.Data), "Publishing progress changed the final floating-point result.");
        Check(previews[^1].SequenceEqual(expected.Data), "Last progress image differs from the completed stack.");
        Check(reads == baselineReads, "Progress caused extra source reads.");
        Check(images.Select((image, i) => image.Data.SequenceEqual(originals[i])).All(equal => equal), "Progress altered source pixels.");
        Check(!previews[0].SequenceEqual(previews[^1]), "Intermediate previews did not show accumulation.");
        if (!improved)
        {
            for (int f = 0; f < images.Length; f++)
            {
                var prefix = LinearStacker.Stack(f + 1, i => images[i], mask, false, Weight);
                Check(prefix.Data.SequenceEqual(previews[f]), "Partial preview differs from its known prefix stack.");
            }
        }
    }

    private static void CheckCancellation()
    {
        using var cancellation = new CancellationTokenSource();
        int previews = 0;
        try
        {
            LinearStacker.Stack(3, _ => new LinearImage(2, 1), null, false, token: cancellation.Token, progress: (_, _) =>
            {
                previews++;
                cancellation.Cancel();
            });
            throw new InvalidOperationException("Cancelled stack completed.");
        }
        catch (OperationCanceledException) { Check(previews == 1, "Cancellation published additional partial images."); }
    }

    private static void CompareCost()
    {
        var image = new LinearImage(800, 500);
        for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = .05f + i % 17 * .001f; }
        var mask = Enumerable.Repeat(1f, image.Width * image.Height).ToArray();
        foreach (bool improved in new[] { false, true })
        {
            // Warm both paths before timing the same input and native arithmetic.
            LinearStacker.Stack(6, _ => image, mask, improved, progress: (_, preview) => { preview.ToPixels(); });
            var clock = Stopwatch.StartNew();
            var before = LinearStacker.Stack(6, _ => image, mask, improved);
            double baseline = clock.Elapsed.TotalMilliseconds;
            clock.Restart();
            var after = LinearStacker.Stack(6, _ => image, mask, improved, progress: (_, preview) => { preview.ToPixels(); });
            Check(before.Data.SequenceEqual(after.Data), "Benchmark result changed with progress enabled.");
            Console.WriteLine($"Linear progress ({(improved ? "improved" : "maximum")}, 800x500, 6 frames): {baseline:F1} ms without previews, {clock.Elapsed.TotalMilliseconds:F1} ms with previews.");
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
