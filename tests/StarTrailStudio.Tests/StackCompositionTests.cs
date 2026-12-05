using System.Reflection;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class StackCompositionTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Stack composition preserves exact means and fallback luminance", Normalization),
        ("Stack composition preserves exact RGB, soft masks and in-place blends", Composition),
        ("Stack composition preserves every preview, frame order and cancellation", Progress)
    ];

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S3011", Justification = "Verify scalar equivalence of private image kernels without adding production API.")]
    private static T PrivateDelegate<T>(string method) where T : Delegate
        => typeof(LinearStacker).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic)!.CreateDelegate<T>();

    private static Task Normalization()
    {
        var normalize = PrivateDelegate<Action<LinearImage, float[], int[], CancellationToken>>("NormalizeBackground");
        foreach (var (width, height) in new[] { (1, 1), (17, 13), (1025, 257) })
        {
            var image = Fixture(width, height, 0);
            var expected = (float[])image.Data.Clone();
            var mean = Enumerable.Range(0, width * height).Select(p => p % 31 / 23f - .01f).ToArray();
            var accepted = Enumerable.Range(0, mean.Length).Select(p => p % 156).ToArray();
            for (int i = 0; i < expected.Length; i++) { expected[i] = accepted[i / 3] > 0 ? expected[i] / accepted[i / 3] : mean[i / 3]; }
            normalize(image, mean, accepted, CancellationToken.None);
            Exact(image.Data, expected);
        }
        return Task.CompletedTask;
    }

    private static Task Composition()
    {
        var blendGround = PrivateDelegate<Action<LinearImage, LinearImage, float[], LinearImage>>("BlendGround");
        var blendStellar = PrivateDelegate<Action<(LinearImage, LinearImage, LinearImage), float[], LinearImage, CancellationToken>>("BlendStellarSignal");
        var preview = PrivateDelegate<Action<int, (LinearImage, LinearImage, LinearImage), float[], LinearImage, Action<int, LinearImage>>>("ReportStellarProgress");
        foreach (var (width, height) in new[] { (1, 1), (17, 13), (1025, 257) })
        {
            var sky = Fixture(width, height, 0); var background = Fixture(width, height, 1); var ground = Fixture(width, height, 2);
            var originals = new[] { sky, background, ground }.Select(image => (float[])image.Data.Clone()).ToArray();
            var mask = Enumerable.Range(0, width * height).Select(p => p % 17 / 16f).ToArray();
            var expectedGround = new float[sky.Data.Length]; var expectedStellar = new float[sky.Data.Length];
            for (int i = 0; i < expectedGround.Length; i++)
            {
                float m = mask[i / 3];
                expectedGround[i] = sky.Data[i] * m + ground.Data[i] * (1 - m);
                expectedStellar[i] = background.Data[i] + sky.Data[i] * m + (ground.Data[i] - background.Data[i]) * (1 - m);
            }
            var output = new LinearImage(width, height);
            blendGround(sky, ground, mask, output); Exact(output.Data, expectedGround);
            int callbacks = 0;
            preview(7, (sky, background, ground), mask, output, (completed, image) =>
            {
                Check(completed == 7, "Composition changed the completed frame number.");
                Exact(image.Data, expectedStellar); callbacks++;
            });
            Check(callbacks == 1, "Composition changed preview callback count.");
            Exact(sky.Data, originals[0]); Exact(background.Data, originals[1]); Exact(ground.Data, originals[2]);
            blendStellar((sky, background, ground), mask, sky, CancellationToken.None); Exact(sky.Data, expectedStellar);
            originals[0].CopyTo(sky.Data, 0);
            blendGround(sky, ground, mask, sky); Exact(sky.Data, expectedGround);
        }
        return Task.CompletedTask;
    }

    private static Task Progress()
    {
        LinearStackProgressTests.Run();
        return Task.CompletedTask;
    }

    private static LinearImage Fixture(int width, int height, int offset)
    {
        var image = new LinearImage(width, height);
        for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = (float)(((i * 7919L + offset * 317) % 20003) / 13000d - .02); }
        return image;
    }

    private static void Exact(float[] actual, float[] expected)
    {
        Check(actual.Length == expected.Length, "Composition changed sample count.");
        for (int i = 0; i < actual.Length; i++)
        {
            Check(BitConverter.SingleToInt32Bits(actual[i]) == BitConverter.SingleToInt32Bits(expected[i]), "Composition changed sample " + i);
        }
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
