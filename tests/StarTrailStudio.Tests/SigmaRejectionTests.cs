using System.Reflection;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class SigmaRejectionTests
{
    private static readonly Action<int, Func<int, LinearImage>, CancellationToken, float[], float[], LinearImage, int[]> Accumulate =
        PrivateDelegate<Action<int, Func<int, LinearImage>, CancellationToken, float[], float[], LinearImage, int[]>>("AccumulateBackground");

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S3011", Justification = "Exercise the rejection phase and its numeric boundaries without exposing private implementation as production API.")]
    private static T PrivateDelegate<T>(string method) where T : Delegate
        => typeof(LinearStacker).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<T>();

    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Sigma rejection preserves exact threshold boundaries", Boundaries),
        ("Sigma rejection preserves RGB sums, acceptance counts and input samples", Accumulation),
        ("Sigma rejection observes cancellation before reading inputs", Cancellation)
    ];

    private static Task Boundaries()
    {
        var prepare = PrivateDelegate<Action<int, float[], int, int, CancellationToken>>("PrepareRejectionLimits");
        // Include the minimum threshold, a wide finite range, subnormals and nonfinite values.
        var variance = new float[1025 * 257];
        for (int i = 0; i < variance.Length; i++) { variance[i] = BitConverter.Int32BitsToSingle((int)((i * 7919L) % int.MaxValue)); }
        variance[0] = 0; variance[1] = 1; variance[2] = -1; variance[3] = float.NaN; variance[4] = float.PositiveInfinity;
        foreach (int count in new[] { 1, 2, 3, 155 })
        {
            var limits = (float[])variance.Clone();
            prepare(count, limits, 1025, 257, CancellationToken.None);
            int roundedUp = 0;
            for (int p = 0; p < variance.Length; p++)
            {
                double threshold = Math.Max(.0001, 1.5 * Math.Sqrt(variance[p] / Math.Max(1, count - 1)));
                float rounded = (float)threshold;
                if (rounded > threshold) { roundedUp++; }
                foreach (float residual in new[] { MathF.BitDecrement(rounded), rounded, MathF.BitIncrement(rounded), 0, float.PositiveInfinity, float.NaN })
                {
                    Check((residual <= threshold) == (residual <= limits[p]), "Cached threshold changed an acceptance boundary.");
                }
            }
            Check(roundedUp > 0, "The fixture must exercise thresholds that round upward.");
        }
        return Task.CompletedTask;
    }

    private static Task Accumulation()
    {
        foreach (var (width, height, count) in new[] { (17, 13, 1), (17, 13, 3), (17, 13, 155), (1025, 257, 7) })
        {
            int pixels = width * height;
            var frames = Enumerable.Range(0, 3).Select(f =>
            {
                var image = new LinearImage(width, height);
                for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = (float)(((i * 7919L + f * 347) % 20003) / 13000d - .02); }
                return image;
            }).ToArray();
            var originals = frames.Select(image => (float[])image.Data.Clone()).ToArray();
            var mean = Enumerable.Range(0, pixels).Select(p => (p % 17) / 13f - .02f).ToArray();
            var variance = Enumerable.Range(0, pixels).Select(p => p % 19 / 5f).ToArray();
            var meanBefore = (float[])mean.Clone();
            var expected = new LinearImage(width, height); var expectedCounts = new int[pixels];
            Reference(count, f => frames[f % frames.Length], mean, variance, expected, expectedCounts);
            var actual = new LinearImage(width, height); var accepted = new int[pixels];
            int reads = 0;
            Accumulate(count, f => { reads++; return frames[f % frames.Length]; }, CancellationToken.None, mean, variance, actual, accepted);
            Check(reads == count, "Rejection changed the number of source reads.");
            Check(accepted.SequenceEqual(expectedCounts), "Rejection changed accepted observation counts.");
            Exact(actual.Data, expected.Data);
            Exact(mean, meanBefore);
            for (int f = 0; f < frames.Length; f++) { Exact(frames[f].Data, originals[f]); }
        }
        return Task.CompletedTask;
    }

    private static void Reference(int count, Func<int, LinearImage> read, float[] mean, float[] variance, LinearImage background, int[] accepted)
    {
        for (int f = 0; f < count; f++)
        {
            var image = read(f);
            for (int p = 0; p < mean.Length; p++)
            {
                bool valid = Math.Abs(image.Luminance(p) - mean[p]) <= Math.Max(.0001, 1.5 * Math.Sqrt(variance[p] / Math.Max(1, count - 1)));
                if (!valid) { continue; }
                accepted[p]++;
                for (int c = 0; c < 3; c++) { background.Data[p * 3 + c] += image.Data[p * 3 + c]; }
            }
        }
    }

    private static Task Cancellation()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        bool stopped = false; int reads = 0;
        var background = new LinearImage(1, 1);
        try { Accumulate(1, _ => { reads++; return background; }, cancellation.Token, [0], [0], background, [0]); }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped && reads == 0 && background.Data.All(value => value == 0), "Canceled rejection read or changed an image.");
        return Task.CompletedTask;
    }

    private static void Exact(float[] actual, float[] expected)
    {
        Check(actual.Length == expected.Length, "Rejection changed sample count.");
        for (int i = 0; i < actual.Length; i++)
        {
            Check(BitConverter.SingleToInt32Bits(actual[i]) == BitConverter.SingleToInt32Bits(expected[i]), "Rejection changed sample " + i);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
