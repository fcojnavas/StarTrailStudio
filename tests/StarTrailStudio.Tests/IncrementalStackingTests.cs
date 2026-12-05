using System.Diagnostics;
using System.IO;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class IncrementalStackingTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Incremental stacking matches fresh regional stacks with comet and improved sky", Numerics),
        ("Incremental stacking reuses preparation and invalidates changed inputs", Preparation),
        ("Incremental stacking retains camera alignment and common crop", Alignment),
        ("Incremental stacking disk cache observes budgets, corruption and cancellation", DiskCache)
    ];

    private static Task Numerics() => InDirectory(directory =>
    {
        var images = RegionalStackingTests.Fixtures();
        var paths = Enumerable.Range(0, images.Length).Select(i => Path.Combine(directory, i + ".fixture")).ToArray();
        foreach (string path in paths) { File.WriteAllText(path, "fixture"); }
        foreach (var ground in Enum.GetValues<GroundStackingMethod>())
        {
            foreach (bool improved in new[] { false, true })
            {
                foreach (bool comet in new[] { false, true }) { CheckTransitions(paths, images, ground, improved, comet); }
            }
        }
        Console.WriteLine("PASS: 64 sky transitions, soft masks, all ground methods, comet and improved sky match fresh float results; first runs remain bit-exact.");
    });

    private static void CheckTransitions(string[] paths, LinearImage[] images, GroundStackingMethod ground, bool improved, bool comet)
    {
        foreach (var sky in Enum.GetValues<GroundStackingMethod>())
        {
            using var cache = new StillStackCache();
            var document = Document(paths);
            document.Stacking.GroundMethod = ground;
            document.Stacking.CometEnabled = comet;
            document.Advanced.Improved = improved;
            cache.Prepare(paths, null, document, paths.Length);
            var original = Stack(images, document, null, null);
            var first = Stack(images, document, cache.Reuse(document, paths, Order(paths), default), null);
            Check(first.Data.SequenceEqual(original.Data), "Caching changed a first stack.");
            document.Stacking.SkyMethod = sky;
            cache.Prepare(paths, null, document, paths.Length);
            var stages = new List<LinearStackingStage>();
            var warm = Stack(images, document, cache.Reuse(document, paths, Order(paths), default), stages);
            var fresh = Stack(images, document, null, null);
            RegionalStackingTests.Near(warm, fresh, $"Warm {sky}/{ground}, improved={improved}, comet={comet}");
            Check(stages.All(s => s.Zone != LinearStackingZone.Ground), "An unchanged ground was recomputed.");
            Check(warm.Data.AsSpan(3, 3).SequenceEqual(fresh.Data.AsSpan(3, 3)), "A pure ground pixel changed.");
            CheckReverseChange(cache, document, paths, images);
        }
    }

    private static void CheckReverseChange(StillStackCache cache, ProjectDocument document, string[] paths, LinearImage[] images)
    {
        document.Stacking.GroundMethod = document.Stacking.GroundMethod == GroundStackingMethod.Darken ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Darken;
        var reuse = cache.Reuse(document, paths, Order(paths), default);
        var stages = new List<LinearStackingStage>();
        var actual = Stack(images, document, reuse, stages);
        RegionalStackingTests.Near(actual, Stack(images, document, null, null), "Ground-only change");
        // Comet Lighten with a single reference uses a different weighting convention.
        if (!document.Stacking.CometEnabled || document.Stacking.SkyMethod != GroundStackingMethod.Lighten || document.Advanced.Improved)
        {
            Check(stages.All(s => s.Zone != LinearStackingZone.Sky), "An unchanged sky was recomputed.");
        }
    }

    private static LinearImage Stack(LinearImage[] images, ProjectDocument document, LinearStackingReuse? reuse, List<LinearStackingStage>? stages)
    {
        var settings = document.Stacking;
        Func<int, double>? weight = settings.CometEnabled && settings.SkyMethod == GroundStackingMethod.Lighten ? i => CometFade.Weight(i, images.Length, settings.CometLength, settings.CometBothEnds) : null;
        return LinearStacker.Stack(images.Length, i => images[i], [1, 0, .35f],
            new LinearStackingOptions(document.Advanced.Improved, settings.GroundMethod, settings.SkyMethod, images[2], stages is null ? null : stages.Add, reuse), weight);
    }

    private static Task Preparation() => InDirectory(directory =>
    {
        var codec = new CountingCodec(new WpfImageCodec());
        var paths = WriteImages(codec, directory);
        var document = Document(paths);
        using var cache = new StillStackCache();
        var firstStages = new List<LinearStackingStage>();
        var watch = Stopwatch.StartNew();
        Render(codec, paths, document, cache, firstStages);
        long firstMilliseconds = watch.ElapsedMilliseconds;
        int firstReads = codec.Reads;
        document.Stacking.SkyMethod = GroundStackingMethod.RejectionMean;
        var stages = new List<LinearStackingStage>();
        watch.Restart();
        var warm = Render(codec, paths, document, cache, stages);
        long warmMilliseconds = watch.ElapsedMilliseconds;
        Check(codec.Reads == firstReads, "Restacking decoded originals or repeated alignment preparation.");
        Check(stages.All(s => s.Zone == LinearStackingZone.Sky), "Restacking ran an unchanged ground pass.");
        using var freshCache = new StillStackCache();
        RegionalStackingTests.Near(warm, Render(codec, paths, document, freshCache, []), "Prepared restack");
        CheckInvalidation(codec, paths, document, cache);
        Console.WriteLine($"PASS: prepared restack performs 0 original decodes; first={firstMilliseconds} ms, warm={warmMilliseconds} ms (small deterministic fixture).");
    });

    private static void CheckInvalidation(CountingCodec codec, string[] paths, ProjectDocument document, StillStackCache cache)
    {
        int reads = codec.Reads;
        document.Frames[0].Development.Full.Exposure = .3;
        var actual = Render(codec, paths, document, cache, []);
        Check(codec.Reads > reads, "Changed development reused old frames.");
        using var fresh = new StillStackCache();
        RegionalStackingTests.Near(actual, Render(codec, paths, document, fresh, []), "Changed development");
        CheckRegionDependencies(document, paths, cache);
        reads = codec.Reads;
        File.SetLastWriteTimeUtc(paths[0], File.GetLastWriteTimeUtc(paths[0]).AddSeconds(2));
        Render(codec, paths, document, cache, []);
        Check(codec.Reads > reads, "Changed source timestamp reused old frames.");
        cache.Prepare(paths, null, document, paths.Length);
        string cachedDirectory = cache.Frames.DirectoryPath;
        cache.Clear();
        Check(!Directory.Exists(cachedDirectory), "Session cleanup left prepared files behind.");
    }

    private static void CheckRegionDependencies(ProjectDocument document, string[] paths, StillStackCache cache)
    {
        var order = Order(paths);
        var reuse = cache.Reuse(document, paths, order, default);
        Check(reuse.Read(LinearStackingZone.Ground) is not null, "Expected a completed ground result.");
        document.Advanced.LightPollution.Enabled = true;
        Check(cache.Reuse(document, paths, order, default).Read(LinearStackingZone.Ground) is null, "Pollution change reused stale regions.");
        document.Advanced.LightPollution.Enabled = false;
        Check(cache.Reuse(document, paths, order.Reverse().ToArray(), default).Read(LinearStackingZone.Ground) is null, "Changed frame order reused a stale region.");
        document.Advanced.SkyNoise.Enabled = true;
        document.Stacking.SkyMethod = GroundStackingMethod.Lighten;
        Check(cache.Reuse(document, paths, order, default).Read(LinearStackingZone.Ground) is null, "Active sky noise reused an unfiltered ground.");
        document.Advanced.SkyNoise.Enabled = false;
        CheckNoiseReport(document, paths, cache);
        document.Sky.Feather += .01;
        cache.Prepare(paths, null, document, paths.Length);
        Check(cache.Preparation is null && cache.Reuse(document, paths, order, default).Read(LinearStackingZone.Ground) is null, "Changed mask reused stale preparation or regions.");
        var corrections = paths.Select(p => new ImageFrame { FilePath = p }).ToArray();
        cache.Prepare(paths, corrections, document, paths.Length);
        cache.Frames.Store(0, new LinearImage(1, 1), default);
        corrections[0].Trails.Add(new TrailCandidate { IsEnabled = true });
        cache.Prepare(paths, corrections, document, paths.Length);
        Check(!cache.Frames.Contains(0), "Changed trail decisions reused old prepared frames.");
    }

    private static void CheckNoiseReport(ProjectDocument document, string[] paths, StillStackCache cache)
    {
        cache.Reuse(document, paths, Order(paths), default);
        var report = new SkyNoiseReductionReport(paths.Length, [new(0, 2, 2, 10, 20)]);
        var empty = new SkyNoiseReductionReport(paths.Length, []);
        cache.PreserveNoiseReport(report, true);
        Check(cache.PreserveNoiseReport(empty, true) == report, "A cache hit discarded the noise report.");
        cache.PreserveNoiseReport(new(paths.Length, [new(1, 1, 0, 0, 20)]), false);
        Check(cache.PreserveNoiseReport(empty, true) == report, "Cumulative processing overwrote an unrelated cached noise report.");
    }

    private static Task Alignment() => InDirectory(directory =>
    {
        var codec = new CountingCodec(new WpfImageCodec());
        var source = new PixelBuffer(256, 160, new byte[256 * 160 * 4]);
        for (int p = 0; p < 256 * 160; p++)
        {
            uint hash = unchecked((uint)p * 747796405u + 2891336453u);
            byte value = (byte)(30 + (hash ^ (hash >> 16)) % 150);
            for (int c = 0; c < 3; c++) { source.Pixels[p * 4 + c] = value; }
            source.Pixels[p * 4 + 3] = 255;
        }
        string[] paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, i + ".png")).ToArray();
        for (int i = 0; i < paths.Length; i++) { codec.Encode(FrameAlignment.Translate(source, new(-i, 0)), paths[i]); }
        var document = Document(paths);
        document.Stacking.AlignFrames = true;
        using var cache = new StillStackCache();
        Render(codec, paths, document, cache, []);
        int reads = codec.Reads;
        document.Stacking.SkyMethod = GroundStackingMethod.RejectionMean;
        var actual = Render(codec, paths, document, cache, []);
        Check(codec.Reads == reads, "Camera registration was repeated for an unchanged input sequence.");
        using var fresh = new StillStackCache();
        RegionalStackingTests.Near(actual, Render(codec, paths, document, fresh, []), "Reused alignment");
        Check(cache.Preparation!.Shifts.SequenceEqual(fresh.Preparation!.Shifts), "Reused camera shifts changed.");
        Check(System.Text.Json.JsonSerializer.Serialize(cache.Preparation.Common) == System.Text.Json.JsonSerializer.Serialize(fresh.Preparation.Common), "Reused common crop changed.");
    });

    private static LinearImage Render(CountingCodec codec, string[] paths, ProjectDocument document, StillStackCache cache, List<LinearStackingStage> stages)
    {
        cache.Prepare(paths, null, document, paths.Length);
        var pipeline = new FramePipeline(codec, paths, null, new(document.Stacking.AlignFrames, null, 30, paths.Length, cache.Preparation), default, preparedCache: cache.Frames);
        cache.Preparation = pipeline.PreparedState;
        pipeline.DevelopFrame = (i, image) => FrameDevelopment.Apply(image, document.Frames[i], document.Sky, pipeline, i, default);
        var renderer = new SequenceRenderer(pipeline, document.Advanced, document.Sky, default, groundMethod: document.Stacking.GroundMethod, regional: document.Stacking)
        {
            StackStageProgress = stages.Add,
            StackReuse = order => cache.Reuse(document, paths, order, default)
        };
        return renderer.Render(Order(paths), paths.Length - 1, new() { Mode = TimelapseMode.Accumulative }, still: true);
    }

    private static Task DiskCache() => InDirectory(_ =>
    {
        var image = new LinearImage(4, 3);
        for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = i * .001234567f; }
        using var cache = new PreparedFrameCache(image.Data.Length * sizeof(float));
        cache.Store(0, image, default);
        Check(cache.Read(0, default)!.Data.SequenceEqual(image.Data), "Disk cache lost float precision.");
        cache.Store(1, image, default);
        Check(cache.Read(1, default) is null, "Disk cache exceeded its budget.");
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        try { cache.Read(0, cancellation.Token); throw new InvalidOperationException("Cancelled read succeeded."); }
        catch (OperationCanceledException) { /* Expected, including on a cache hit. */ }
        cache.Remove(0);
        cache.Store(1, image, default);
        Check(cache.Read(1, default) is not null, "Removing an entry did not reclaim the budget.");
        File.WriteAllBytes(Path.Combine(cache.DirectoryPath, "1.float"), [0]);
        Check(cache.Read(1, default) is null, "Corrupt cache should fall back to computation.");
    });

    private static string[] WriteImages(CountingCodec codec, string directory)
    {
        var paths = Enumerable.Range(0, 6).Select(i => Path.Combine(directory, i + ".tiff")).ToArray();
        for (int i = 0; i < paths.Length; i++)
        {
            var image = new LinearImage(24, 16);
            for (int k = 0; k < image.Data.Length; k++) { image.Data[k] = .05f + (k % 19) * .003f + i * .001f; }
            image.Data[i * 3] += .2f;
            codec.EncodeLinear(image, paths[i]);
        }
        return paths;
    }

    private static ProjectDocument Document(string[] paths) => new()
    {
        Frames = paths.Select(p => new ImageFrame { FilePath = p }).ToList(),
        Sky = new() { Polygon = [new(0, 0), new(.5, 0), new(.5, 1), new(0, 1)], Feather = 0 },
        Stacking = new() { GroundMethod = GroundStackingMethod.Darken, ReferenceFramePath = paths[2] }
    };

    private static int[] Order(string[] paths) => Enumerable.Range(0, paths.Length).ToArray();
    private static void Check(bool condition, string message) { if (!condition) { throw new InvalidOperationException(message); } }

    private static Task InDirectory(Action<string> run)
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-incremental-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try { run(directory); }
        finally { Directory.Delete(directory, true); }
        return Task.CompletedTask;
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
