using System.Diagnostics;
using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task TestStarRemovalAsync()
    {
        string directory = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../artifacts/star-removal-verification"));
        Directory.CreateDirectory(directory);
        var codec = new WpfImageCodec();
        var frames = Enumerable.Range(0, 5).Select(StarRemovalFixture).ToArray();
        var paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"input-{i}.png")).ToArray();
        for (int i = 0; i < paths.Length; i++) { codec.Encode(frames[i], paths[i]); }
        var original = (byte[])frames[2].Pixels.Clone();
        var watch = Stopwatch.StartNew();
        var updates = new List<TrailAnalysisProgress>();
        var analysis = await new TrailAnalysisService(codec).AnalyzeAsync(paths, new InlineProgress<TrailAnalysisProgress>(updates.Add), CancellationToken.None, includeStars: true);
        Assert(updates.Where(p => p.FrameTrails is not null).SelectMany(p => p.FrameTrails!).All(t => t.Kind != TrailKind.Star), "Progress copied individual stars into UI updates.");
        Console.WriteLine($"Stellar analysis: {watch.ElapsedMilliseconds} ms for five 128x128 frames.");
        var stars = analysis[2].Where(t => t.Kind == TrailKind.Star).ToArray();
        Assert(stars.Length == 2 && stars.All(t => !t.IsEnabled), "Detect fixed and drifting stellar sources, deselected by default.");
        var disabled = TemporalTrailCleaner.Correct(frames[1], frames[2], frames[3], stars);
        Assert(disabled.Pixels.SequenceEqual(original), "Disabled stars changed the image.");
        analysis.SelectMany(f => f).ToList().ForEach(t => t.IsEnabled = t.Kind == TrailKind.Star);
        var corrections = Enumerable.Range(0, paths.Length).Select(i => new ImageFrame
        {
            FilePath = paths[i], TrailsAnalyzed = true, StarsAnalyzed = true, Trails = analysis[i],
            TrailPreviousPath = i > 0 ? paths[i - 1] : null, TrailNextPath = i + 1 < paths.Length ? paths[i + 1] : null
        }).ToArray();
        var corrected = TemporalTrailCleaner.Correct(frames[1], frames[2], frames[3], analysis[2]);
        Assert(corrected.Width == 128 && corrected.Height == 128, "Stellar correction changed dimensions.");
        Assert(corrected.Pixels[(20 * 128 + 20) * 4] == 20 && corrected.Pixels[(40 * 128 + 44) * 4] == 20, "Stellar light was not replaced by the local background.");
        Assert(corrected.Pixels[(85 * 128 + 50) * 4] == 210 && corrected.Pixels[(20 * 128 + 95) * 4] == 230, "Transient aircraft and point lights must remain.");
        Assert(frames[2].Pixels.SequenceEqual(original), "Correction modified the original fixture.");
        Assert(Enumerable.Range(0, 128 * 128).All(p => corrected.Pixels[p * 4 + 3] == original[p * 4 + 3]), "Correction changed alpha.");
        codec.Encode(corrected, Path.Combine(directory, "corrected.png"));
        var decoded = codec.Decode(Path.Combine(directory, "corrected.png"));
        Assert(decoded.Pixels.SequenceEqual(corrected.Pixels), "Exported correction differs from processed pixels.");
        var options = new StackOptions { UseEndpointsAsReferences = true };
        var stacked = await new StackingCoordinator(codec).StackAsync(paths, null, null, CancellationToken.None, corrections, options);
        Assert(stacked.Pixels[(20 * 128 + 20) * 4] == 20 && stacked.Pixels[(40 * 128 + 44) * 4] == 20, "Stars leaked into the stack.");
        Assert(stacked.Pixels[(85 * 128 + 50) * 4] == 210, "Stellar removal erased the aircraft stack.");
        codec.Encode(stacked, Path.Combine(directory, "stacked.png"));
        await VerifyStellarEndpointsAsync(codec, paths, corrections);
        VerifyLinearStarRemoval(codec, paths, corrections);
        VerifyScaledStellarMasks(frames, analysis[2]);
        MeasureStellarDetectionCost();
        await VerifyStarProjectAsync(directory, corrections);
        await VerifyStellarCacheAsync(paths[2], frames[2]);
        await VerifyStarCancellationAsync(frames);
    }

    private static async Task VerifyStellarCacheAsync(string path, PixelBuffer original)
    {
        var star = new TrailCandidate { Kind = TrailKind.Star, X1 = 40 / 128d, X2 = 60 / 128d, Y1 = 85 / 128d, Y2 = 85 / 128d, Radius = .02 };
        var aircraft = new TrailCandidate { Kind = TrailKind.Aircraft, IsEnabled = false, X1 = 10 / 128d, X2 = 90 / 128d, Y1 = 85 / 128d, Y2 = 85 / 128d, Radius = .02 };
        var frame = new ImageFrame { FilePath = path, Trails = [star, aircraft] };
        var cache = new StackResultCache();
        var settings = new StackSettings(false, 70, false, false, true, false);
        int renders = 0;
        Task<PixelBuffer> Render()
        {
            renders++;
            return Task.FromResult(TemporalTrailCleaner.CorrectStars(original, frame.Trails));
        }
        var protectedResult = await cache.GetOrCreateAsync([path], [frame], settings, Render, CancellationToken.None);
        Assert(protectedResult.Pixels[(85 * 128 + 50) * 4] == 210, "Crossing track protection was lost.");
        aircraft.Y1 = aircraft.Y2 = 0;
        var unprotectedResult = await cache.GetOrCreateAsync([path], [frame], settings, Render, CancellationToken.None);
        Assert(renders == 2 && unprotectedResult.Pixels[(85 * 128 + 50) * 4] == 20, "Changing an unselected protective mask reused a stale stellar result.");
    }

    private static void VerifyScaledStellarMasks(PixelBuffer[] frames, List<TrailCandidate> trails)
    {
        PixelBuffer DoubleSize(PixelBuffer source)
        {
            var pixels = new byte[256 * 256 * 4];
            for (int y = 0; y < 256; y++)
            {
                for (int x = 0; x < 256; x++) { Array.Copy(source.Pixels, ((y / 2) * 128 + x / 2) * 4, pixels, (y * 256 + x) * 4, 4); }
            }
            return new PixelBuffer(256, 256, pixels);
        }
        var corrected = TemporalTrailCleaner.Correct(DoubleSize(frames[1]), DoubleSize(frames[2]), DoubleSize(frames[3]), trails);
        Assert(corrected.Pixels[(40 * 256 + 40) * 4] == 20 && corrected.Pixels[(80 * 256 + 88) * 4] == 20, "Normalized stellar masks did not scale to export resolution.");
        Assert(corrected.Pixels[(170 * 256 + 100) * 4] == 210, "Scaled masks changed the aircraft track.");
    }

    private static void MeasureStellarDetectionCost()
    {
        var image = new PixelBuffer(1280, 720, new byte[1280 * 720 * 4]);
        for (int y = 10; y < 710; y += 40)
        {
            for (int x = 10; x < 1270; x += 40) { SetPixel(image, x, y, 180); }
        }
        var timer = Stopwatch.StartNew();
        TemporalTrailCleaner.Detect(image, image, image);
        long ordinaryMs = timer.ElapsedMilliseconds;
        long allocationStart = GC.GetAllocatedBytesForCurrentThread();
        timer.Restart();
        var stars = TemporalTrailCleaner.DetectStars(image, image, image);
        Assert(stars.Count == 576, "Deterministic large-field fixture lost stellar sources.");
        Console.WriteLine($"1280x720: ordinary detection {ordinaryMs} ms; additional stellar detection {timer.ElapsedMilliseconds} ms, {(GC.GetAllocatedBytesForCurrentThread() - allocationStart) / (1024d * 1024):F1} MiB allocated.");
    }

    private static async Task VerifyStellarEndpointsAsync(WpfImageCodec codec, string[] paths, ImageFrame[] corrections)
    {
        Assert(corrections[0].Trails.Count(t => t.Kind == TrailKind.Star) == 2 && corrections[^1].Trails.Count(t => t.Kind == TrailKind.Star) == 2, "Endpoint stellar sources were not detected.");
        var coordinator = new StackingCoordinator(codec);
        foreach (bool comet in new[] { false, true })
        {
            var stacked = await coordinator.StackAsync(paths, null, null, CancellationToken.None, corrections, new StackOptions { CometEnabled = comet });
            Assert(stacked.Pixels[(20 * 128 + 20) * 4] == 20 && stacked.Pixels[(40 * 128 + 40) * 4] == 20, "Endpoint stars leaked into a full-sequence or comet stack.");
        }
        var pipeline = new FramePipeline(codec, paths, corrections, new FramePreparation(false, null, 30), CancellationToken.None);
        Assert(Math.Abs(pipeline.Read(0).Data[(20 * 128 + 20) * 3] - LinearImage.ToLinear(20 / 255d)) < 1e-7, "Linear endpoint retained a stellar source.");
    }

    private static async Task VerifyStarProjectAsync(string directory, ImageFrame[] corrections)
    {
        var document = new ProjectDocument { Name = "Stellar removal verification", Frames = corrections.ToList() };
        document.Stacking.RemoveNonStellarTrails = true;
        document.Stacking.RemoveStars = true;
        document.Stacking.RemoveAircraft = document.Stacking.RemoveSatellites = document.Stacking.RemoveAsteroids = document.Stacking.RemoveUnknownTrails = false;
        document.Stacking.UseEndpointsAsReferences = true;
        var store = new ProjectDocumentStore();
        string projectPath = Path.Combine(directory, "verification.stproj");
        await store.SaveAsync(document, projectPath);
        var loaded = await store.LoadAsync(projectPath);
        Assert(loaded.Stacking.RemoveStars && loaded.Frames[2].StarsAnalyzed && loaded.Frames[2].Trails.Any(t => t.Kind == TrailKind.Star && t.IsEnabled), "Stellar settings or masks were lost on save.");
    }

    private static async Task VerifyStarCancellationAsync(PixelBuffer[] frames)
    {
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        bool cancelled = false;
        try { TemporalTrailCleaner.DetectStars(frames[1], frames[2], frames[3], token: cancellation.Token); }
        catch (OperationCanceledException) { cancelled = true; }
        Assert(cancelled, "Stellar detection ignored cancellation.");
    }

    private static PixelBuffer StarRemovalFixture(int index)
    {
        var image = new PixelBuffer(128, 128, new byte[128 * 128 * 4]);
        for (int p = 0; p < 128 * 128; p++)
        {
            image.Pixels[p * 4] = image.Pixels[p * 4 + 1] = image.Pixels[p * 4 + 2] = 20;
            image.Pixels[p * 4 + 3] = 255;
        }
        for (int y = 19; y <= 21; y++)
        {
            for (int x = 19; x <= 21; x++) { SetPixel(image, x, y, 180); }
        }
        for (int x = 40 + index; x <= 44 + index; x++) { SetPixel(image, x, 40, 160); }
        if (index == 2)
        {
            for (int x = 10; x <= 90; x++) { SetPixel(image, x, 85, 210); }
            SetPixel(image, 95, 20, 230);
            SetPixel(image, 95, 35, 35); // Dim transient light must not use sky brightness as stellar support.
        }
        return image;
    }

    private static void VerifyLinearStarRemoval(WpfImageCodec codec, string[] paths, ImageFrame[] corrections)
    {
        var pipeline = new FramePipeline(codec, paths, corrections, new FramePreparation(false, null, 30), CancellationToken.None);
        var original = codec.DecodeLinear(paths[2]);
        var clean = pipeline.Read(2);
        Assert(Math.Abs(clean.Data[(20 * 128 + 20) * 3] - original.Data[0]) < 1e-7, "Linear correction reintroduced persistent stellar light.");
        Assert(Math.Abs(clean.Data[(85 * 128 + 50) * 3] - original.Data[(85 * 128 + 50) * 3]) < 1e-7, "Linear correction changed an unselected aircraft.");
        var precise = new LinearImage(128, 128);
        Array.Fill(precise.Data, .01234567f);
        precise.Data[(20 * 128 + 20) * 3] = .8f;
        TemporalTrailCleaner.RemoveStars(precise, corrections[2].Trails);
        Assert(Math.Abs(precise.Data[(20 * 128 + 20) * 3] - .01234567f) < 1e-9 && Math.Abs(precise.Data[0] - .01234567f) < 1e-9, "Star filling lost float precision.");
        var crossing = corrections[2].Trails.Select(t => t.Snapshot()).ToList();
        crossing.Add(new TrailCandidate { Kind = TrailKind.Star, IsEnabled = true, X1 = .3, X2 = .3, Y1 = 85 / 128d, Y2 = 85 / 128d, Radius = .02 });
        var protectedImage = TemporalTrailCleaner.Correct(codec.Decode(paths[1]), codec.Decode(paths[2]), codec.Decode(paths[3]), crossing);
        Assert(protectedImage.Pixels[(85 * 128 + 38) * 4] == 210, "A stellar mask erased a crossing aircraft track.");
    }
}
