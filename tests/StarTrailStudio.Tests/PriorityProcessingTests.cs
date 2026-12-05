using System.IO;
using System.Text.Json;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class PriorityProcessingTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
        [("Priority timelapse cache, development, export recipe and decoded motion", Run)];

    private static Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new MotionCodec(directory, 20);
            VerifyCache(codec);
            VerifyDevelopment(codec, directory);
            VerifyVideo(codec, directory);
        }
        finally { Directory.Delete(directory, true); }
        return Task.CompletedTask;
    }

    private static void VerifyCache(MotionCodec codec)
    {
        var settings = new TimelapseSettings { Mode = TimelapseMode.Accumulative, Height = 0 };
        var sky = new SkyMask { Feather = 0, Polygon = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)] };
        int[] indices = settings.Select(codec.Paths.Length);
        codec.Reads = 0;
        var frames = new FramePipeline(codec, codec.Paths, null, new(false, null, 30), default);
        var renderer = new SequenceRenderer(frames, new() { Improved = true }, sky, default);
        renderer.Analyze(indices, settings);
        var expected = indices.Select((_, i) => renderer.Render(indices, i, settings)).ToArray();
        int before = codec.Reads;
        codec.Reads = 0;
        string cachePath;
        using (var cache = new PreparedFrameCache())
        {
            cachePath = cache.DirectoryPath;
            frames = new FramePipeline(codec, codec.Paths, null, new(false, null, 30), default, preparedCache: cache);
            renderer = new SequenceRenderer(frames, new() { Improved = true }, sky, default);
            renderer.Analyze(indices, settings);
            for (int i = 0; i < indices.Length; i++)
            {
                Check(renderer.Render(indices, i, settings).Data.SequenceEqual(expected[i].Data), "Caching changed float samples.");
            }
            Check(codec.Reads == codec.Paths.Length + 1, "Prepared frames were decoded repeatedly.");
            var copy = cache.Read(0, default)!;
            float first = copy.Data[0];
            copy.Data[0] = 12;
            Check(BitConverter.SingleToInt32Bits(cache.Read(0, default)!.Data[0]) == BitConverter.SingleToInt32Bits(first), "Caller mutated the cached frame.");
        }
        Check(!Directory.Exists(cachePath), "Temporary frame cache was not removed.");
        using var tiny = new PreparedFrameCache(1);
        tiny.Store(0, expected[0], default);
        Check(tiny.Read(0, default) is null, "Cache exceeded its disk budget.");
        Console.WriteLine($"Prepared cache: {before} -> {codec.Reads} decodes; {indices.Length} exact improved outputs.");
    }

    private static void VerifyDevelopment(MotionCodec codec, string directory)
    {
        var document = new ProjectDocument();
        document.Timelapse.Height = 0;
        document.Timelapse.UsePhotoDevelopment = true;
        var photo = new ImageFrame { FilePath = codec.Paths[0] };
        photo.Development.Full.Exposure = 1;
        document.Frames.Add(photo);
        string output = Path.Combine(directory, "develop");
        Export(codec, document, [0], "tiff", output);
        var decoded = new WpfImageCodec().DecodeLinear(Path.Combine(output, "000000.tiff"));
        Check(Math.Abs(decoded.Data[0] - .02) < .0001, "Photo development was not applied to export.");
        using var recipe = JsonDocument.Parse(File.ReadAllText(output + ".export.json"));
        var root = recipe.RootElement;
        Check(root.GetProperty("Inputs")[0].GetString() == codec.Paths[0], "Export recipe lost input order.");
        Check(root.GetProperty("Document").GetProperty("Timelapse").GetProperty("UsePhotoDevelopment").GetBoolean(), "Export recipe lost development.");
        Check(root.GetProperty("Width").GetInt32() == 128 && root.GetProperty("FrameCount").GetInt32() == 1, "Export recipe dimensions/count differ.");
        document.Timelapse.UsePhotoDevelopment = false;
        output = Path.Combine(directory, "neutral");
        Export(codec, document, [0], "tiff", output);
        decoded = new WpfImageCodec().DecodeLinear(Path.Combine(output, "000000.tiff"));
        Check(Math.Abs(decoded.Data[0] - .01) < .0001, "Legacy exports unexpectedly applied photo development.");
    }

    private static void VerifyVideo(MotionCodec codec, string directory)
    {
        foreach (var mode in Enum.GetValues<TimelapseMode>())
        {
            foreach (bool reverse in new[] { false, true }) { VerifyMotion(codec, directory, mode, reverse); }
        }
    }

    private static void VerifyMotion(MotionCodec codec, string directory, TimelapseMode mode, bool reverse)
    {
        var document = new ProjectDocument();
        var settings = document.Timelapse;
        settings.Mode = mode; settings.Reverse = reverse; settings.Height = 0; settings.Last = 8;
        settings.Window = 3; settings.Deflicker = true;
        int[] indices = settings.Select(codec.Paths.Length);
        string output = Path.Combine(directory, $"{mode}-{reverse}.mp4");
        Export(codec, document, indices, "mp4", output);
        var video = VideoPixelReader.Decode(output);
        Check(video.Width == 128 && video.Height == 96 && video.Frames.Count == 8, "Encoded video dimensions/count changed.");
        for (int i = 0; i < indices.Length; i++)
        {
            int first = mode switch { TimelapseMode.Normal => i, TimelapseMode.Moving => Math.Max(0, i - 2), _ => 0 };
            double expected = indices.Skip(first).Take(i - first + 1).Average(index => 15.5 + index * 5);
            double actual = Centroid(video.Frames[i].Luma, video.Width);
            Check(Math.Abs(actual - expected) < 1, $"Decoded {mode} reverse={reverse}, frame {i}: centroid {actual}, expected {expected}.");
            Check(video.Frames[i].Time == i * 400000L, "Encoded frame timing changed.");
        }
        Console.WriteLine($"Decoded MP4: {mode}, reverse={reverse}; all 8 motion positions verified.");
    }

    private static double Centroid(byte[] luma, int width)
    {
        double moment = 0, weight = 0;
        for (int i = 0; i < luma.Length; i++)
        {
            double value = Math.Max(0, luma[i] - 100);
            moment += (i % width) * value; weight += value;
        }
        return moment / weight;
    }

    private static void Export(MotionCodec codec, ProjectDocument document, int[] indices, string kind, string output) =>
        new TimelapseExportService(codec, new(codec.Paths, null, document, indices, kind, output),
            new InlineProgress<TimelapseProgress>(_ => { }), default).Run();

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private sealed class MotionCodec : IImageCodec
    {
        private readonly WpfImageCodec _inner = new();
        private readonly Dictionary<string, LinearImage> _images = [];
        public string[] Paths { get; }
        public int Reads { get; set; }
        public MotionCodec(string directory, int count)
        {
            Paths = Enumerable.Range(0, count).Select(i => Path.Combine(directory, $"motion-{i}.tiff")).ToArray();
            for (int i = 0; i < count; i++)
            {
                var image = new LinearImage(128, 96);
                Array.Fill(image.Data, .01f);
                for (int y = 40; y < 48; y++)
                {
                    for (int x = 12 + i * 5; x < 20 + i * 5; x++) { Array.Fill(image.Data, .7f, (y * 128 + x) * 3, 3); }
                }
                _images.Add(Paths[i], image);
                _inner.EncodeLinear(image, Paths[i]);
            }
        }
        public LinearImage DecodeLinear(string path, int? maximum = null) { Reads++; return _images[path].Copy(); }
        public ImageMetadata ReadMetadata(string path) => _inner.ReadMetadata(path);
        public PixelBuffer Decode(string path, int? maxDimension = null) => DecodeLinear(path, maxDimension).ToPixels();
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => Decode(path, maximum);
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => _inner.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => _inner.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90) => _inner.EncodeLinear(image, path, quality);
    }
}
