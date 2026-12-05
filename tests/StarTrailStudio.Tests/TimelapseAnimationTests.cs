using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class TimelapseAnimationTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Timelapse animation timeline groups inputs and repeats states across phases", Timeline),
        ("Timelapse animation preserves stellar color, heads, backgrounds and foreground", Rendering),
        ("Timelapse animation exports matching preview, sequence, MP4 and persisted settings", ExportAndPersistence),
        ("Timelapse animation UI binds timing, comet, checkpoints and localized controls", Program.TimelapseAnimationUi)
    ];
    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    public static Task Timeline()
    {
        var settings = new TimelapseSettings { Mode = TimelapseMode.Accumulative };
        Check(new TimelapseTimeline(settings, 0).FrameCount == 0, "Empty selection produced video.");
        var automatic = new TimelapseTimeline(settings, 12);
        Check(automatic.FrameCount == 12 && automatic.At(0).Last == 0 && automatic.At(11).Last == 11, "Legacy timing changed.");
        settings.GrowthSeconds = 12;
        var shortPlan = new TimelapseTimeline(settings, 600);
        Check(shortPlan.FrameCount == 300 && shortPlan.At(0).Last == 1 && shortPlan.At(299).Last == 599, "600 shots must produce 300 complete stacks.");
        Check(Enumerable.Range(0, 300).All(i => shortPlan.At(i).Last == i * 2 + 1), "Grouping dropped source contributions.");
        settings.GrowthSeconds = 6d / 25;
        var longPlan = new TimelapseTimeline(settings, 3);
        Check(Enumerable.Range(0, 6).Select(i => longPlan.At(i).Last).Distinct().SequenceEqual(new[] { 0, 1, 2 }), "Long growth must repeat states and retain every input.");
        settings.GrowthSeconds = 0;
        settings.IntroSeconds = 2d / 25;
        settings.HoldSeconds = 3d / 25;
        var phases = new TimelapseTimeline(settings, 12);
        Check(phases.IntroFrames == 2 && phases.GrowthFirst == 1 && phases.GrowthFrames == 11 && phases.FrameCount == 16, "Incorrect phase timing.");
        Check(phases.At(1).Last == phases.At(2).Last && phases.At(2).First == 1, "Intro-to-growth transition jumped.");
        Check(phases.At(12) == phases.At(15), "Hold must freeze the final stack.");
        VerifyTimelineEdges(settings);
        return Task.CompletedTask;
    }

    private static void VerifyTimelineEdges(TimelapseSettings settings)
    {
        settings.IntroSeconds = 1;
        var repeatedIntro = new TimelapseTimeline(settings, 3);
        Check(repeatedIntro.IntroFrames == 25 && repeatedIntro.GrowthFirst == 1 && repeatedIntro.At(24).Last == 1, "Long intro lost the remaining growth input.");
        Check(new TimelapseTimeline(settings, 1).IntroFrames == 0, "One source cannot animate an intro.");
        settings.Mode = TimelapseMode.Normal;
        Check(new TimelapseTimeline(settings, 12).FrameCount == 12, "Trail phases affected Normal.");
        settings.Mode = TimelapseMode.Moving;
        Check(new TimelapseTimeline(settings, 12).IntroFrames == 0, "Moving trails used an accumulative intro.");
        settings.Reverse = true; settings.First = 2; settings.Last = 10; settings.Step = 2;
        Check(settings.Select(12).SequenceEqual(new[] { 9, 7, 5, 3, 1 }), "Timing changed range, step or reverse.");
        settings.GrowthSeconds = double.NaN;
        bool rejected = false;
        try { _ = new TimelapseTimeline(settings, 12); }
        catch (ArgumentException) { rejected = true; }
        Check(rejected, "Invalid duration accepted.");
    }

    private static SkyMask Sky() => new() { Feather = 0, Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] };
    private static int Star(int input, int channel = 0) => (8 * 64 + 4 + input * 4) * 3 + channel;

    private static string[] Sources(string directory, WpfImageCodec codec)
    {
        Directory.CreateDirectory(directory);
        return Enumerable.Range(0, 12).Select(i =>
        {
            var image = new LinearImage(64, 48);
            for (int p = 0; p < 64 * 48; p++)
            {
                image.Data[p * 3] = .02f;
                image.Data[p * 3 + 1] = .03f;
                image.Data[p * 3 + 2] = .04f;
            }
            image.Data[Star(i)] = .8f; image.Data[Star(i, 1)] = .4f; image.Data[Star(i, 2)] = .2f;
            image.Data[(40 * 64 + 10) * 3] = .1f + i * .01f;
            string path = Path.Combine(directory, $"source-{i:D2}.tiff");
            codec.EncodeLinear(image, path);
            return path;
        }).ToArray();
    }

    private static SequenceRenderer Renderer(WpfImageCodec codec, string[] paths)
    {
        var pipeline = new FramePipeline(codec, paths, null, new(false, null, 30), CancellationToken.None);
        return new(pipeline, new(), Sky(), CancellationToken.None);
    }

    public static Task Rendering()
    {
        string directory = Path.Combine(Path.GetTempPath(), "animation-tests-" + Guid.NewGuid().ToString("N"));
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Sources(directory, codec);
            var settings = new TimelapseSettings { Mode = TimelapseMode.Accumulative, Height = 0 };
            int[] indices = settings.Select(paths.Length);
            var renderer = Renderer(codec, paths);
            var partial = renderer.Render(indices, 3, settings);
            Check(Enumerable.Range(0, 4).All(i => partial.Data[Star(i)] > .79) && partial.Data[Star(4)] < .021, "Grouped accumulation skipped sources or leaked future stars.");
            Check(renderer.Render(indices, 3, settings).Data.SequenceEqual(partial.Data), "Repeated state changed.");
            Check(renderer.Render(indices, 1, settings).Data[Star(3)] < .021, "Seeking backwards leaked later sources.");
            var normal = Renderer(codec, paths).Render(indices, 11, settings);
            settings.Comet = true;
            settings.CometTail = CometTailMode.Fixed; settings.CometTailFrames = 3;
            var faded = Renderer(codec, paths).Render(indices, 11, settings);
            Near(faded.Data[Star(11)], .8, "Head lost brightness");
            Near(faded.Data[Star(10)], .02 + (.8 - .02) * 4 / 9, "Fixed tail length ignored");
            var earlier = Renderer(codec, paths).Render(indices, 7, settings);
            Near(earlier.Data[Star(6)], faded.Data[Star(10)], "Fixed tail length changed with accumulated history");
            Near(faded.Data[Star(0)], .02, "Expired tail did not return to sky background");
            Near(faded.Data[0], .02, "Comet changed empty sky");
            Near(faded.Data[(40 * 64 + 10) * 3], normal.Data[(40 * 64 + 10) * 3], "Comet changed foreground");
            VerifyWeights(codec, paths, settings, indices);
            settings.Mode = TimelapseMode.Moving; settings.Window = 3;
            var moving = Renderer(codec, paths).Render(indices, 11, settings);
            Near(moving.Data[Star(0)], .02, "Moving trail failed to expire");
            Near(moving.Data[Star(11)], .8, "Moving head dimmed");
            settings.Mode = TimelapseMode.Accumulative; settings.Reverse = true;
            var reversed = Renderer(codec, paths).Render(settings.Select(12), 11, settings);
            Near(reversed.Data[Star(0)], .8, "Reverse comet head is on the wrong end");
            CompareCometCost();
            return Task.CompletedTask;
        }
        finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
    }

    private static void VerifyWeights(WpfImageCodec codec, string[] paths, TimelapseSettings settings, int[] indices)
    {
        settings.CometTail = CometTailMode.Proportional;
        settings.CometLength = 50; settings.CometSoftness = 1; settings.CometMinimum = 20;
        var linear = Renderer(codec, paths).Render(indices, 11, settings);
        Near(linear.Data[Star(0)], .02 + (.8 - .02) * .2, "Minimum brightness ignored");
        Near(linear.Data[Star(8)], .02 + (.8 - .02) * .6, "Proportional length ignored");
        Near(linear.Data[Star(8, 1)], .03 + (.4 - .03) * .6, "Fade changed green star color");
        Near(linear.Data[Star(8, 2)], .04 + (.2 - .04) * .6, "Fade changed blue star color");
        settings.CometSoftness = 3;
        var soft = Renderer(codec, paths).Render(indices, 11, settings);
        Check(soft.Data[Star(8)] < linear.Data[Star(8)] - .1, "Fade curve ignored.");
        settings.CometMinimum = 100;
        var full = Renderer(codec, paths).Render(indices, 11, settings);
        Check(Enumerable.Range(0, 12).All(i => Math.Abs(full.Data[Star(i)] - .8) < .0001), "100% minimum must preserve every star.");
    }

    private static void Near(double actual, double expected, string message) => Check(Math.Abs(actual - expected) < .0001, $"{message}: {actual} vs {expected}.");

    private static void CompareCometCost()
    {
        var images = Enumerable.Range(0, 24).Select(i =>
        {
            var image = new LinearImage(256, 128);
            Array.Fill(image.Data, .02f);
            image.Data[(30 * 256 + 10 + i * 4) * 3] = .8f;
            return image;
        }).ToArray();
        float[] mask = Enumerable.Range(0, 256 * 128).Select(p => p / 256 < 64 ? 1f : 0f).ToArray();
        foreach (bool residual in new[] { false, true })
        {
            var options = new LinearStackingOptions(residual, GroundStackingMethod.Lighten);
            _ = LinearStacker.Stack(24, i => images[i], mask, options, i => Math.Pow((i + 1d) / 24, 2));
            long allocated = GC.GetTotalAllocatedBytes(true);
            var watch = System.Diagnostics.Stopwatch.StartNew();
            for (int count = 1; count <= 24; count++)
            {
                _ = LinearStacker.Stack(count, i => images[i], mask, options, i => Math.Pow((i + 1d) / count, 2));
            }
            Console.WriteLine($"Synthetic comet, 24 x 256x128, residual={residual}: {watch.Elapsed.TotalMilliseconds:F1} ms, {(GC.GetTotalAllocatedBytes(true) - allocated) / 1048576d:F1} MiB allocated (not peak RAM).");
        }
    }

    public static async Task ExportAndPersistence()
    {
        string directory = Path.Combine(Path.GetTempPath(), "animation-export-" + Guid.NewGuid().ToString("N"));
        try
        {
            var codec = new WpfImageCodec();
            var paths = Sources(directory, codec);
            var document = Document(paths);
            var store = new ProjectDocumentStore();
            string project = Path.Combine(directory, "animation.stproj");
            await store.SaveAsync(document, project);
            var loaded = await store.LoadAsync(project);
            Check(JsonSerializer.Serialize(document.Timelapse) == JsonSerializer.Serialize(loaded.Timelapse), "Animation settings did not round-trip.");
            var legacy = JsonSerializer.Deserialize<TimelapseSettings>("{\"Comet\":true}")!;
            Near(legacy.GrowthSeconds + legacy.IntroSeconds + legacy.HoldSeconds, 0, "Legacy timings changed");
            Near(legacy.CometSoftness, 2, "Legacy comet default changed");
            VerifyExports(codec, paths, document, directory);
            if (Environment.GetEnvironmentVariable("STARTRAIL_ANIMATION_REVIEW") is { Length: > 0 } review) { await Review(review); }
        }
        finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
    }

    private static ProjectDocument Document(string[] paths) => new()
    {
        Name = "Timelapse animation review", Sky = Sky(),
        Frames = paths.Select(p => new ImageFrame { FilePath = p, PixelWidth = 64, PixelHeight = 48 }).ToList(),
        Timelapse = new() { Mode = TimelapseMode.Accumulative, Height = 1080, Comet = true, GrowthSeconds = 4d / 25, IntroSeconds = 2d / 25, HoldSeconds = 3d / 25, CometTail = CometTailMode.Fixed, CometTailFrames = 4, CometLength = 70, CometSoftness = 1.5, CometMinimum = 15 }
    };

    private static void VerifyExports(WpfImageCodec codec, string[] paths, ProjectDocument document, string directory)
    {
        int[] indices = document.Timelapse.Select(paths.Length);
        int updates = 0;
        var progress = new InlineProgress<TimelapseProgress>(p => { if (p.Work == TimelapseWork.Rendering) { updates = p.Done; } });
        foreach (string kind in new[] { "tiff", "preview", "mp4" })
        {
            string output = Path.Combine(directory, kind == "mp4" ? "animation.mp4" : kind);
            new TimelapseExportService(codec, new(paths, null, document, indices, kind, output), progress, CancellationToken.None).Run();
            Check(updates == 9, "Export and preview did not use the same output timeline.");
            if (kind == "mp4") { VerifyVideo(output); continue; }
            string extension = kind == "preview" ? "jpg" : kind;
            Check(Directory.GetFiles(output).Length == 9, "Wrong sequence frame count.");
            Check(File.ReadAllBytes(Path.Combine(output, "000005." + extension)).SequenceEqual(File.ReadAllBytes(Path.Combine(output, "000008." + extension))), "Final hold kept changing the comet.");
            if (kind == "tiff") { VerifySequence(codec, output); }
        }
    }

    private static void VerifyVideo(string output)
    {
        var metadata = VideoPixelReader.Decode(output);
        Check(metadata.Frames.Count == 9, "MP4 has the wrong number of frames.");
        Check(metadata.Frames[8].Time == 3_200_000, "MP4 timestamps do not match 25 FPS.");
    }

    private static void VerifySequence(WpfImageCodec codec, string output)
    {
        using var record = JsonDocument.Parse(File.ReadAllText(output + ".export.json"));
        Check(record.RootElement.GetProperty("FrameCount").GetInt32() == 9, "Export record counted inputs instead of outputs.");
        Near(record.RootElement.GetProperty("DurationSeconds").GetDouble(), .36, "Incorrect recorded duration");
        var first = codec.DecodeLinear(Path.Combine(output, "000000.tiff"));
        Check(first.Data[Star(0)] > .79 && first.Data[Star(1)] < .021, "Intro accumulated trails.");
        var final = codec.DecodeLinear(Path.Combine(output, "000005.tiff"));
        Check(final.Data[Star(0)] < .021 && final.Data[Star(11)] > .79, "Growth included pre-intro stars or lost its head.");
        Check(Enumerable.Range(1, 11).All(i => final.Data[Star(i)] > .1), "Accelerated export dropped a selected source contribution.");
    }

    public static async Task Review(string directory)
    {
        var paths = Sources(Path.GetFullPath(directory), new WpfImageCodec());
        await new ProjectDocumentStore().SaveAsync(Document(paths), Path.Combine(directory, "animation.stproj"));
    }
}
