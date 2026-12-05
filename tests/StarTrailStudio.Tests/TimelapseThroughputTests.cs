using System.IO;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class TimelapseThroughputTests
{
    public static Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var original = new WpfImageCodec();
            var paths = Enumerable.Range(0, 8).Select(i => Path.Combine(directory, $"{i}.tiff")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                var image = new LinearImage(64, 48);
                Array.Fill(image.Data, .0137f * (i + 1));
                original.EncodeLinear(image, paths[i]);
            }
            VerifyReadsAndCurves(original, paths, false);
            VerifyReadsAndCurves(original, paths, true);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
        return Task.CompletedTask;
    }

    private static void VerifyReadsAndCurves(WpfImageCodec original, string[] paths, bool deflicker)
    {
        var codec = new CountingCodec(original);
        var frames = new FramePipeline(codec, paths, null, new(false, null, 30), CancellationToken.None);
        var renderer = new SequenceRenderer(frames, new(), new(), CancellationToken.None);
        var settings = new TimelapseSettings { Reverse = true, Exposure = .7, Deflicker = deflicker, SmoothingRadius = 2 };
        int[] indices = settings.Select(paths.Length);
        double[] expectedLevels = indices.Select(i => TemporalPhotometry.Measure(original.DecodeLinear(paths[i]), settings.Reference)).ToArray();
        double[] expectedCorrections = deflicker ? TemporalPhotometry.Corrections(expectedLevels, 2) : new double[indices.Length];
        renderer.Analyze(indices, settings);
        Check(deflicker || codec.Reads == 1, "Disabled deflicker must not decode an analysis pass.");
        for (int i = 0; i < indices.Length; i++)
        {
            var expected = original.DecodeLinear(paths[indices[i]]);
            expected.Expose(settings.Exposure + expectedCorrections[i]);
            Check(renderer.Render(indices, i, settings).Data.SequenceEqual(expected.Data), "Rendering changed linear samples.");
        }
        Check(renderer.Levels.SequenceEqual(expectedLevels), "Deferred photometry changed the original curve.");
        Check(renderer.Corrections.SequenceEqual(expectedCorrections), "Deflicker correction changed.");
        Check(deflicker || codec.Reads == paths.Length + 1, "Normal rendering decoded an input more than once after setup.");
        Console.WriteLine($"Deflicker={deflicker}: {codec.Reads} linear decodes for {paths.Length} outputs; exact samples and curves.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private sealed class CountingCodec(IImageCodec inner) : IImageCodec
    {
        public int Reads { get; private set; }
        public LinearImage DecodeLinear(string path, int? maximum = null) { Reads++; return inner.DecodeLinear(path, maximum); }
        public ImageMetadata ReadMetadata(string path) => inner.ReadMetadata(path);
        public PixelBuffer Decode(string path, int? maxDimension = null) => inner.Decode(path, maxDimension);
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => inner.DecodePreview(path, maximum);
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => inner.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => inner.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90) => inner.EncodeLinear(image, path, quality);
    }
}
