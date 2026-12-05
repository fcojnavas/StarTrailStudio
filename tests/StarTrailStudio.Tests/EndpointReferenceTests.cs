using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class EndpointReferenceTests
{
    public static async Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            var coordinator = new StackingCoordinator(codec);
            string[] paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                byte[] pixels = Enumerable.Range(0, 128 * 16).SelectMany(_ => new byte[] { 20, 20, 20, 255 }).ToArray();
                pixels[(10 + 20 * i) * 4] = 240;
                codec.Encode(new PixelBuffer(128, 16, pixels), paths[i]);
            }

            ImageFrame[] frames = paths.Select((p, i) => new ImageFrame { FilePath = p, TrailsAnalyzed = true, TrailPreviousPath = i > 0 ? paths[i - 1] : null, TrailNextPath = i + 1 < paths.Length ? paths[i + 1] : null }).ToArray();
            foreach (bool reverse in new[]
            {
                false,
                true
            }

            )
            {
                foreach (bool comet in new[]
                {
                    false,
                    true
                }

                )
                {
                    await AssertCometEndpointsAsync(directory, codec, coordinator, paths, frames, reverse, comet);
                }
            }

            bool refused = false;
            try
            {
                await coordinator.StackAsync(paths, null, null, default, options: new StackOptions { UseEndpointsAsReferences = true });
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }

            Check(refused, "Reference-only endpoints need correction.");
            refused = false;
            try
            {
                await coordinator.StackAsync(paths[..2], null, null, default, corrections: frames[..2], options: new StackOptions { UseEndpointsAsReferences = true });
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }

            Check(refused, "Reference-only endpoints need at least three frames.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static void Check(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static async Task AssertCometEndpointsAsync(string directory, WpfImageCodec codec, StackingCoordinator coordinator, string[] paths, ImageFrame[] frames, bool reverse, bool comet)
    {
        foreach (bool both in new[]
        {
            false,
            true
        }

        )
        {
            var output = new CumulativeOutput(codec, new CumulativeOptions(directory));
            var result = await coordinator.StackAsync(paths, null, null, default, corrections: frames, options: new StackOptions { CometEnabled = comet, CometLength = 50, CometBothEnds = both, ReverseOrder = reverse, UseEndpointsAsReferences = true }, cumulative: output);
            var regular = await coordinator.StackAsync(paths, null, null, default, corrections: frames, options: new StackOptions { CometEnabled = comet, CometLength = 50, CometBothEnds = both, ReverseOrder = reverse, UseEndpointsAsReferences = true });
            var expected = await coordinator.StackAsync(paths[1..^1], null, null, default, options: new StackOptions { CometEnabled = comet, CometLength = 50, CometBothEnds = both, ReverseOrder = reverse });
            Check(result.Pixels.SequenceEqual(expected.Pixels) && regular.Pixels.SequenceEqual(expected.Pixels), "Reference endpoints leaked into stacking or distorted comet weights.");
            Check(Directory.GetFiles(output.DirectoryPath).Length == 3, "Reference endpoints generated cumulative steps.");
            Check(codec.Decode(Path.Combine(output.DirectoryPath, "000003.png")).Pixels.SequenceEqual(result.Pixels), "Final cumulative step differs from reference-only stack.");
        }
    }
}
