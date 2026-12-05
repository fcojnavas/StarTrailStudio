using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class CumulativeStackTests
{
    public static async Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            var coordinator = new StackingCoordinator(codec);
            string[] paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"input{i}.png")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                byte[] pixels = Enumerable.Range(0, 2400 * 4).SelectMany(_ => new byte[] { 10, 10, 10, 255 }).ToArray();
                pixels[(20 + i * 100) * 4] = 220;
                codec.Encode(new PixelBuffer(2400, 4, pixels), paths[i]);
            }

            var output = new CumulativeOutput(codec, new CumulativeOptions(directory, Every: 2));
            var final = await coordinator.StackAsync(paths, null, null, default, cumulative: output);
            Check(Directory.GetFiles(output.DirectoryPath).Select(Path.GetFileName).Order().SequenceEqual(new[] { "000001.png", "000002.png", "000003.png" }), "Wrong cumulative interval or missing final step.");
            var second = codec.Decode(Path.Combine(output.DirectoryPath, "000001.png"));
            Check(second.Width == 2400 && second.Pixels[120 * 4] == 220 && second.Pixels[220 * 4] == 10, "Cumulative steps must contain only processed photos at native resolution.");
            Check(codec.Decode(Path.Combine(output.DirectoryPath, "000003.png")).Pixels.SequenceEqual(final.Pixels), "Last cumulative frame differs from final export.");
            var reversedOutput = new CumulativeOutput(codec, new CumulativeOptions(directory));
            var reversed = await coordinator.StackAsync(paths, null, null, default, options: new StackOptions { ReverseOrder = true }, cumulative: reversedOutput);
            Check(codec.Decode(Path.Combine(reversedOutput.DirectoryPath, "000001.png")).Pixels.SequenceEqual(codec.Decode(paths[^1]).Pixels), "Reverse sequence did not start with the last photo.");
            Check(reversed.Pixels.SequenceEqual(final.Pixels), "Reversing plain Lighten changed the result.");
            foreach (bool bothEnds in new[]
            {
                false,
                true
            }

            )
            {
                var cometOutput = new CumulativeOutput(codec, new CumulativeOptions(directory));
                var comet = await coordinator.StackAsync(paths, null, null, default, options: new StackOptions { CometEnabled = true, CometLength = 50, CometBothEnds = bothEnds, ReverseOrder = true }, cumulative: cometOutput);
                var regular = await coordinator.StackAsync(paths, null, null, default, options: new StackOptions { CometEnabled = true, CometLength = 50, CometBothEnds = bothEnds, ReverseOrder = true });
                Check(comet.Pixels.SequenceEqual(regular.Pixels), "Cumulative comet changed final rendering.");
                var initial = codec.Decode(Path.Combine(cometOutput.DirectoryPath, "000001.png"));
                Check(initial.Pixels[20 * 4] == 0, "Comet sequence included a future anchor photo.");
            }

            var cancelledOutput = new CumulativeOutput(codec, new CumulativeOptions(directory));
            using var cancel = new CancellationTokenSource();
            bool stopped = false;
            try
            {
                await coordinator.StackAsync(paths, null, new ProgressInline(_ => cancel.Cancel()), cancel.Token, cumulative: cancelledOutput);
            }
            catch (OperationCanceledException)
            {
                stopped = true;
            }

            Check(stopped && Directory.GetFiles(cancelledOutput.DirectoryPath).Length == 1 && !Directory.GetFiles(cancelledOutput.DirectoryPath).Any(p => p.Contains("partial")), "Cancellation left partial output or kept rendering.");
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

    private sealed class ProgressInline(Action<StackProgress> report) : IProgress<StackProgress>
    {
        public void Report(StackProgress value) => report(value);
    }
}
