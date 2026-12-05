using System.Diagnostics;
using System.IO;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class RegionalStackingResourceTests
{
    public static void Run()
    {
        var images = Enumerable.Range(0, 6).Select(f =>
        {
            var image = new LinearImage(1280, 720);
            Array.Fill(image.Data, .04f + f * .01f);
            return image;
        }).ToArray();
        var mask = Enumerable.Range(0, 1280 * 720).Select(p => p / 1280 < 360 ? 1f : 0f).ToArray();
        var configurations = new[]
        {
            new LinearStackingOptions(false, GroundStackingMethod.Darken),
            new LinearStackingOptions(false, GroundStackingMethod.RejectionMean, GroundStackingMethod.Darken),
            new LinearStackingOptions(false, GroundStackingMethod.Lighten, GroundStackingMethod.SingleFrame, images[2])
        };
        var lines = new List<string> { "Six prepared 1280x720 float RGB frames; illustrative times with no performance pass threshold." };
        foreach (var options in configurations)
        {
            LinearStacker.Stack(images.Length, i => images[i], mask, options);
            long allocated = GC.GetTotalAllocatedBytes();
            var clock = Stopwatch.StartNew();
            LinearStacker.Stack(images.Length, i => images[i], mask, options);
            lines.Add($"Sky {options.SkyMethod}, ground {options.GroundMethod}: {clock.Elapsed.TotalMilliseconds:F1} ms; {GC.GetTotalAllocatedBytes() - allocated} bytes allocated (not peak RAM).");
        }
        string report = string.Join(Environment.NewLine, lines);
        string directory = Path.GetFullPath("artifacts/regional-stacking");
        Directory.CreateDirectory(directory);
        File.WriteAllText(Path.Combine(directory, "resources.txt"), report);
        Console.WriteLine(report);
    }
}
