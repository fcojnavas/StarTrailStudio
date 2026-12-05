using StarTrailStudio.App.Controls;
using System.Windows.Media.Imaging;
using System.Windows.Controls;
using StarTrailStudio.App;
using StarTrailStudio.App.ViewModels;
using System.ComponentModel;
using System.Windows;
using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Uri ThemeUri(string theme) => new($"pack://application:,,,/StarTrailStudio;component/Themes/{theme}.xaml", UriKind.Absolute);
    public static async Task<int> Main(string[] args)
    {
        if (args is ["--star-removal-review-native", var nativeInput, var nativeOutput])
        {
            await ReviewStarRemovalAsync(nativeInput, nativeOutput, 3, null);
            return 0;
        }
        if (args is ["--star-removal-review", var starInput, var starOutput])
        {
            await ReviewStarRemovalAsync(starInput, starOutput);
            return 0;
        }
        if (args is ["--star-removal-review", var sequenceInput, var sequenceOutput, var frameCount])
        {
            await ReviewStarRemovalAsync(sequenceInput, sequenceOutput, int.Parse(frameCount, System.Globalization.CultureInfo.InvariantCulture));
            return 0;
        }
        if (args is ["--temperature-review", .. var temperaturePaths])
        {
            RawTemperatureTests.Review(temperaturePaths);
            return 0;
        }
        if (args is ["--raw-review", var rawInput, var rawOutput])
        {
            DevelopTests.RawReview(rawInput, rawOutput);
            return 0;
        }
        if (args is ["--sky-noise-review" or "--sky-noise-review-native", var noiseInput, var noiseOutput])
        {
            SkyNoiseTests.Review(noiseInput, noiseOutput, args[0].EndsWith("-native", StringComparison.Ordinal));
            return 0;
        }
        if (args is ["--light-pollution-review", var pollutionInput, var pollutionOutput])
        {
            LightPollutionTests.Review(pollutionInput, pollutionOutput);
            return 0;
        }
        if (IsViewportTest(args))
        {
            await RunViewportTestAsync(args[0]);
            return 0;
        }
        return await RunSkyNoiseCommandAsync(args);
    }

    private static async Task<int> RunSkyNoiseCommandAsync(string[] args)
    {
        if (args is ["--incremental-stacking-ui"]) { await RunIncrementalStackingUiAsync(); return 0; }
        if (args is ["--viewport-tests" or "--viewport-ui"]) { await TestViewportInteractionAsync(args[0] == "--viewport-ui"); Console.WriteLine("Viewport interaction tests passed."); return 0; }
        if (args is ["--sky-noise-tests"]) { await SkyNoiseTests.Run(); Console.WriteLine("Sky noise tests passed."); return 0; }
        if (args is ["--sky-noise-ui-tests"]) { await RunSkyNoiseReportUiTestsAsync(); Console.WriteLine("Sky noise report UI tests passed."); return 0; }
        return await RunCommandAsync(args);
    }

    private static async Task<int> RunCommandAsync(string[] args)
    {
        if (args is ["--studio-review", var studioInput, var studioOutput])
        {
            await StudioTests.Review(studioInput, studioOutput);
            return 0;
        }

        if (args is ["--exif", _, ..])
        {
            PrintExif(args);
            return 0;
        }

        if (args is ["--gap-tests"])
        {
            await GapFillerRegressionTests.Run();
            await ProcessingOptionsTests.Gaps();
            Console.WriteLine("Gap regression tests passed.");
            return 0;
        }

        if (args is ["--gap-review", _, _, ..])
        {
            return ReviewGaps(args);
        }

        if (args is ["--preview-benchmark", _])
        {
            var codec = new WpfImageCodec();
            var watch = System.Diagnostics.Stopwatch.StartNew();
            var oldPreview = codec.Decode(args[1], 2200);
            Console.WriteLine($"Full decode + resize: {watch.ElapsedMilliseconds} ms, {oldPreview.Width}x{oldPreview.Height}");
            watch.Restart();
            var cache = new PreviewFrameCache(codec);
            var reduced = cache.Get(args[1]);
            Console.WriteLine($"Reduced decode: {watch.ElapsedMilliseconds} ms, {reduced.Width}x{reduced.Height}");
            watch.Restart();
            Assert(ReferenceEquals(reduced, cache.Get(args[1])), "Preview cache did not reuse the buffer.");
            Console.WriteLine($"Cached read: {watch.Elapsed.TotalMilliseconds:F2} ms");
            return 0;
        }

        if (args is ["--samples" or "--samples-full" or "--analyze" or "--candidates", _, _])
        {
            return await ReviewSamples(args);
        }

        return await RunRegressionTestsAsync(args);
    }

    static Task TestLightenAsync()
    {
        var accumulator = new LightenAccumulator(2, 1);
        accumulator.Add(new PixelBuffer(2, 1, [10, 20, 30, 255, 80, 5, 40, 255]));
        accumulator.Add(new PixelBuffer(2, 1, [15, 12, 50, 255, 20, 90, 35, 255]));
        byte[] expected = [15, 20, 50, 255, 80, 90, 40, 255];
        byte[] actual = accumulator.Snapshot().Pixels;
        Assert(actual.SequenceEqual(expected), $"Expected [{string.Join(',', expected)}], got [{string.Join(',', actual)}].");
        return Task.CompletedTask;
    }

    static async Task TestCometPipelineAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                byte[] pixels = Enumerable.Range(0, 5).SelectMany(x => new byte[] { 10, 10, 10, 255 }).ToArray();
                for (int c = 0; c < 3; c++)
                {
                    pixels[i * 4 + c] = 200;
                }

                codec.Encode(new PixelBuffer(5, 1, pixels), paths[i]);
            }

            var coordinator = new StackingCoordinator(codec);
            PixelBuffer single = await coordinator.StackAsync(paths, null, null, CancellationToken.None, options: new StackOptions { CometEnabled = true, CometLength = 50 });
            PixelBuffer both = await coordinator.StackAsync(paths, null, null, CancellationToken.None, options: new StackOptions { CometEnabled = true, CometLength = 50, CometBothEnds = true });
            PixelBuffer preview = await coordinator.StackAsync(paths, 2200, null, CancellationToken.None, options: new StackOptions { CometEnabled = true, CometLength = 50, CometBothEnds = true });
            Assert(Enumerable.Range(0, 5).Select(i => single.Pixels[i * 4]).SequenceEqual(new byte[] { 10, 50, 100, 150, 200 }), "Single-ended trail or static background is incorrect.");
            Assert(Enumerable.Range(0, 5).Select(i => both.Pixels[i * 4]).SequenceEqual(new byte[] { 10, 100, 200, 100, 10 }), "Double-ended trail is incorrect.");
            Assert(preview.Pixels.SequenceEqual(both.Pixels), "Preview and export use different comet settings.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static async Task TestCometProgressAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 200).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                byte[] pixels = Enumerable.Range(0, 201).SelectMany(_ => new byte[] { 40, 40, 40, 255 }).ToArray();
                for (int c = 0; c < 3; c++)
                {
                    pixels[i * 4 + c] = 220;
                }

                codec.Encode(new PixelBuffer(201, 1, pixels), paths[i]);
            }

            var coordinator = new StackingCoordinator(codec);
            foreach (bool bothEnds in new[]
            {
                false,
                true
            }

            )
            {
                var updates = new List<StackProgress>();
                PixelBuffer result = await coordinator.StackAsync(paths, 2200, new InlineProgress<StackProgress>(updates.Add), CancellationToken.None, options: new StackOptions { CometEnabled = true, CometLength = 70, CometBothEnds = bothEnds });
                PixelBuffer[] previews = updates.Where(u => u.Preview is not null).Select(u => u.Preview!).ToArray();
                Assert(previews.Length > 1 && previews.All(p => p.Pixels[200 * 4] == 40), "Preview exposure ramps from black.");
                Assert(previews[0].Pixels.Where((_, i) => i % 4 == 0).Max() == 220, "Initial comet preview has no full-brightness anchor.");
                Assert(Enumerable.Range(0, 200).Count(i => result.Pixels[i * 4] >= 110) >= 150, "70% trails are still too short.");
                var reference = new LightenAccumulator(201, 1);
                for (int i = 0; i < paths.Length; i++)
                {
                    reference.Add(codec.Decode(paths[i]), CometFade.Weight(i, 200, 70, bothEnds));
                }

                Assert(result.Pixels.SequenceEqual(reference.Snapshot().Pixels), "Preview anchor changed the final blend.");
                Assert(previews[^1].Pixels.SequenceEqual(result.Pixels), "Last preview differs from final result.");
                Assert(updates.Select(u => u.Completed).SequenceEqual(updates.Select(u => u.Completed).Order()), "Progress went backwards.");
            }

            using var cancelled = new CancellationTokenSource();
            await cancelled.CancelAsync();
            bool rejected = false;
            try
            {
                await coordinator.StackAsync(paths, 2200, null, cancelled.Token, options: new StackOptions { CometEnabled = true });
            }
            catch (OperationCanceledException)
            {
                rejected = true;
            }

            Assert(rejected, "Comet stacking ignored cancellation.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static Task TestCometAsync()
    {
        Assert(Numeric.NearlyEqual(CometFade.Weight(4, 5, 40, false), 1), "Head must retain full brightness.");
        Assert(CometFade.Weight(0, 5, 70, false) == 0, "Tail must fade out.");
        Assert(CometFade.Weight(2, 5, 20, false) < CometFade.Weight(2, 5, 90, false), "Short trails must fade faster.");
        foreach (int count in new[]
        {
            1,
            2,
            5,
            6
        }

        )
        {
            double[] weights = Enumerable.Range(0, count).Select(i => CometFade.Weight(i, count, 70, true)).ToArray();
            Assert(weights.SequenceEqual(weights.Reverse()) && Numeric.NearlyEqual(weights.Max(), 1), "Both ends must be symmetric with a full-brightness center.");
        }

        Assert(Enumerable.Range(0, 200).Count(i => CometFade.Weight(i, 200, 70, false) >= .5) >= 150, "At 70%, most of a 200-frame trail should retain at least half brightness.");
        Assert(Enumerable.Range(0, 200).All(i => Numeric.NearlyEqual(CometFade.Weight(i, 200, 100, true), 1)), "Maximum length must preserve the complete trail.");
        var accumulator = new LightenAccumulator(1, 1);
        var input = new PixelBuffer(1, 1, [200, 100, 40, 255]);
        accumulator.Add(input, .5);
        Assert(accumulator.Snapshot().Pixels.SequenceEqual(new byte[] { 100, 50, 20, 255 }), "Fade must weight RGB without fading alpha.");
        Assert(input.Pixels[0] == 200, "Source pixels were changed.");
        accumulator.Add(new PixelBuffer(1, 1, [20, 80, 10, 255]));
        Assert(accumulator.Snapshot().Pixels.SequenceEqual(new byte[] { 100, 80, 20, 255 }), "Weighted accumulation must still choose brightest channels.");
        return Task.CompletedTask;
    }

    static async Task TestProjectRoundTripAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string path = Path.Combine(directory, "round-trip.stproj");
        try
        {
            var original = new ProjectDocument
            {
                Name = "Orion"
            };
            original.Frames.Add(new ImageFrame { FilePath = @"C:\images\frame-001.jpg", PixelWidth = 8256, PixelHeight = 5504 });
            original.Stacking.FillGaps = true;
            original.Stacking.CometEnabled = true;
            original.Stacking.CometBothEnds = true;
            original.Stacking.CometLength = 42;
            original.Stacking.ReverseOrder = true;
            original.Stacking.CumulativeEnabled = true;
            original.Stacking.CumulativeDirectory = "sequence-output";
            original.Stacking.CumulativeFormat = "jpg";
            original.Stacking.CumulativeEvery = 3;
            original.Stacking.RemoveNonStellarTrails = true;
            original.Stacking.UseEndpointsAsReferences = true;
            original.Frames[0].TrailsAnalyzed = true;
            original.Frames[0].Trails.Add(new TrailCandidate { X1 = .1, Y1 = .2, X2 = .3, Y2 = .4, Radius = .002, IsEnabled = false, Kind = TrailKind.Asteroid });
            original.Stacking.RemoveAsteroids = false;
            var store = new ProjectDocumentStore();
            await store.SaveAsync(original, path);
            ProjectDocument loaded = await store.LoadAsync(path);
            AssertRestoredProject(loaded);
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    static async Task TestImagePipelineAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        string firstPath = Path.Combine(directory, "first.png");
        string secondPath = Path.Combine(directory, "second.png");
        string resultPath = Path.Combine(directory, "result.png");
        try
        {
            var codec = new WpfImageCodec();
            codec.Encode(new PixelBuffer(1, 1, [10, 20, 30, 255]), firstPath);
            codec.Encode(new PixelBuffer(1, 1, [30, 15, 40, 255]), secondPath);
            var coordinator = new StackingCoordinator(codec);
            PixelBuffer result = await coordinator.StackAsync([firstPath, secondPath], null, null, CancellationToken.None);
            codec.Encode(result, resultPath);
            PixelBuffer decoded = codec.Decode(resultPath);
            Assert(decoded.Pixels.SequenceEqual(new byte[] { 30, 20, 40, 255 }), "The encoded stack does not contain the expected pixel.");
        }
        finally
        {
            if (Directory.Exists(directory))
            {
                Directory.Delete(directory, true);
            }
        }
    }

    static void Assert(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }

    static PixelBuffer Sky(int size = 128)
    {
        byte[] pixels = new byte[size * size * 4];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = pixels[i + 1] = pixels[i + 2] = 20;
            pixels[i + 3] = 255;
        }

        return new PixelBuffer(size, size, pixels);
    }

    static void SetPixel(PixelBuffer image, int x, int y, byte value)
    {
        int p = (y * image.Width + x) * 4;
        image.Pixels[p] = image.Pixels[p + 1] = image.Pixels[p + 2] = value;
    }

    static Task TestTrailDetectionAsync()
    {
        PixelBuffer starPrevious = Sky(256), starCurrent = Sky(256), starNext = Sky(256);
        for (int x = 80; x < 110; x++)
        {
            SetPixel(starPrevious, x - 50, 60, 180);
            SetPixel(starCurrent, x, 60, 180);
            SetPixel(starNext, x + 50, 60, 180);
        }

        for (int x = 100; x < 220; x++)
        {
            SetPixel(starCurrent, x, 150, 200);
        }

        Assert(TemporalTrailCleaner.Detect(starPrevious, starCurrent, starNext).Count == 2, "Test fixture must expose the fixed-radius stellar false positive.");
        var protectedTrails = TemporalTrailCleaner.Detect(starPrevious, starCurrent, starNext, stellarMotionRadius: 50);
        Assert(protectedTrails.Count == 1 && protectedTrails[0].Y1 > .5, "A moving elongated star must be protected while the isolated transient remains detectable.");
        var wide = new CaptureGeometry(5, 14, null);
        var tele = new CaptureGeometry(60, 200, null);
        Assert(tele.StarDisplacementRadius(2200, 1467, null, null) > wide.StarDisplacementRadius(2200, 1467, null, null), "Long focal length and exposure did not expand stellar protection.");
        PixelBuffer previous = Sky(), current = Sky(), next = Sky();
        AddStationaryForeground(previous, current, next);
        // Changing foreground illumination must not be mistaken for a new line.
        for (int y = 80; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                SetPixel(current, x, y, (byte)(current.Pixels[(y * 128 + x) * 4] * 1.5));
            }
        }

        SetPixel(previous, 49, 60, 200);
        SetPixel(current, 50, 60, 200);
        SetPixel(next, 51, 60, 200);
        for (int x = 10; x <= 50; x++)
        {
            SetPixel(current, x, 25, 100);
        }

        for (int x = 75; x <= 93; x++)
        {
            SetPixel(current, x, x - 40, 75);
        }

        List<TrailCandidate> trails = TemporalTrailCleaner.Detect(previous, current, next);
        Assert(trails.Count == 2, $"Expected two trails, found {trails.Count}.");
        Assert(trails.All(t => t.Y1 < .6 && t.Y2 < .6), "Foreground was detected.");
        Assert(TemporalTrailCleaner.Detect(previous, previous, previous).Count == 0, "Static frame produced detections.");
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        try
        {
            TemporalTrailCleaner.Detect(previous, current, next, canceled.Token);
            throw new InvalidOperationException("Cancellation ignored.");
        }
        catch (OperationCanceledException)
        { /* Expected rejection is the behavior under test. */
        }

        try
        {
            TemporalTrailCleaner.Detect(Sky(64), current, next);
            throw new InvalidOperationException("Dimension mismatch ignored.");
        }
        catch (ArgumentException)
        { /* Expected rejection is the behavior under test. */
        }

        return Task.CompletedTask;
    }

    static async Task TestBroadAircraftAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 4).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            for (int i = 0; i < 4; i++)
            {
                var frame = Sky(512);
                DrawAircraftFixture(i, frame);
                codec.Encode(frame, paths[i]);
            }

            var result = await new TrailAnalysisService(codec).AnalyzeAsync(paths, null, CancellationToken.None);
            Assert(result[0].Count == 0 && result[3].Count == 0, "Endpoints were changed.");
            Assert(result[1].Count == 1 && result[2].Count == 2 && result[1].Concat(result[2]).All(t => t.Kind == TrailKind.Aircraft && t.IsEnabled), "Wide aircraft should be enabled in both frames; diffuse patches should be rejected.");
            var clean = TemporalTrailCleaner.Correct(codec.Decode(paths[0]), codec.Decode(paths[1]), codec.Decode(paths[2]), result[1]);
            Assert(clean.Pixels[(100 * 512 + 100) * 4] == 20, "Broad aircraft core survived correction.");
            var lastClean = TemporalTrailCleaner.Correct(codec.Decode(paths[1]), codec.Decode(paths[2]), codec.Decode(paths[3]), result[2]);
            Assert(lastClean.Pixels[(100 * 512 + 367) * 4 + 2] == 20 && lastClean.Pixels[(140 * 512 + 367) * 4 + 2] == 220, "Only the isolated fragment on the confirmed aircraft trajectory should be corrected.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static async Task TestShortTracksAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 8).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                var frame = Sky(256);
                DrawShortTrackStars(i, frame);
                codec.Encode(frame, paths[i]);
            }

            Assert(TemporalTrailCleaner.Detect(codec.Decode(paths[0]), codec.Decode(paths[1]), codec.Decode(paths[2])).Count == 0, "The new fixture must be too short for the ordinary single-frame detector.");
            var result = await new TrailAnalysisService(codec).AnalyzeAsync(paths, null, CancellationToken.None);
            Assert(result[0].Count == 0 && result[^1].Count == 0, "Endpoints must remain unmodified.");
            Assert(result.Skip(1).SkipLast(1).All(f => f.Count == 1 && f[0].Kind == TrailKind.Satellite && f[0].IsEnabled && f[0].RequiresSequenceSupport), "Only the sustained short satellite track should be accepted in all interior frames.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static Task TestTrailCorrectionAsync()
    {
        var background = Sky();
        var widthsImage = Sky();
        for (int x = 10; x < 100; x++)
        {
            SetPixel(widthsImage, x, 20, 150);
            for (int y = 58; y <= 62; y++)
            {
                SetPixel(widthsImage, x, y, 150);
            }
        }

        var widths = TemporalTrailCleaner.Detect(background, widthsImage, background).OrderBy(t => t.Y1).ToArray();
        Assert(widths.Length == 2 && widths[0].Radius < widths[1].Radius, "Thin and thick trails must have distinct mask widths.");
        var colors = new HashSet<string>();
        foreach (TrailKind kind in Enum.GetValues<TrailKind>())
        {
            widths[0].Kind = kind;
            var overlay = TemporalTrailCleaner.Overlay(widthsImage, [widths[0]]);
            colors.Add(Convert.ToHexString(overlay.Pixels.AsSpan((20 * 128 + 40) * 4, 3)));
            Assert(overlay.Pixels[(40 * 128 + 40) * 4] == widthsImage.Pixels[(40 * 128 + 40) * 4], "Overlay painted outside the mask.");
        }

        Assert(colors.Count == Enum.GetValues<TrailKind>().Length, "Each trail type must have a distinct overlay color.");
        PixelBuffer previous = Sky(), current = Sky(), next = Sky();
        for (int x = 10; x <= 50; x++)
        {
            SetPixel(current, x, 25, 100);
        }

        SetPixel(current, 70, 70, 210); // Unrelated star outside the mask.
        SetPixel(current, 30, 25, 230);
        SetPixel(previous, 30, 25, 230); // Persistent star within the mask.
        byte[] original = (byte[])current.Pixels.Clone();
        List<TrailCandidate> trails = TemporalTrailCleaner.Detect(previous, current, next);
        Assert(trails.Count > 0, "Missing test trail.");
        PixelBuffer clean = TemporalTrailCleaner.Correct(previous, current, next, trails);
        Assert(clean.Pixels[(25 * 128 + 20) * 4] == 20, "Trail not reconstructed.");
        Assert(clean.Pixels[(25 * 128 + 30) * 4] == 230, "Persistent star damaged.");
        Assert(clean.Pixels[(70 * 128 + 70) * 4] == 210, "Unmasked star damaged.");
        Assert(current.Pixels.SequenceEqual(original), "Input was mutated.");
        foreach (TrailCandidate t in trails)
        {
            t.IsEnabled = false;
        }

        Assert(TemporalTrailCleaner.Correct(previous, current, next, trails).Pixels.SequenceEqual(original), "Disabled masks applied.");
        // The same normalized mask must operate at export resolution.
        PixelBuffer large = Sky(256), reference = Sky(256);
        for (int x = 20; x <= 100; x++)
        {
            SetPixel(large, x, 50, 100);
        }

        foreach (TrailCandidate t in trails)
        {
            t.IsEnabled = true;
        }

        Assert(TemporalTrailCleaner.Correct(reference, large, reference, trails).Pixels[(50 * 256 + 40) * 4] == 20, "Mask did not scale to export resolution.");
        return Task.CompletedTask;
    }

    static Task TestPhotoExifAsync()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".jpg");
        try
        {
            var metadata = new System.Windows.Media.Imaging.BitmapMetadata("jpg");
            void Set(int tag, object value) => metadata.SetQuery("/app1/ifd/exif/{ushort=" + tag + "}", value);
            Set(36867, "2026:09:02 23:14:15");
            Set(33434, (1UL << 32) | 5UL);
            Set(33437, (10UL << 32) | 28UL);
            Set(34855, (ushort)1600);
            Set(41987, (ushort)0);
            var encoder = new System.Windows.Media.Imaging.JpegBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(new WpfImageCodec().ToBitmapSource(Sky(32)), null, metadata, null));
            using (var stream = File.Create(path))
            {
                encoder.Save(stream);
            }

            var exif = PhotoExif.Read(path);
            Assert(exif.WhiteBalance == 0 && exif.WhiteBalanceSummary.Contains("Auto"), "Automatic white balance must be read as an explicit zero value.");
            Assert((exif with { WhiteBalance = 1 }).WhiteBalanceSummary.Contains("Manual"), "Manual white balance must be displayed.");
            Assert(exif.CapturedAt == new DateTime(2026, 9, 2, 23, 14, 15, DateTimeKind.Unspecified) && Numeric.NearlyEqual(exif.ExposureSeconds, 5) && Numeric.NearlyEqual(exif.Aperture, 2.8) && exif.Iso == 1600, "EXIF capture fields were not decoded correctly.");
            Assert(CaptureGeometry.Read(path) is null, "Missing equivalent focal length must not be invented.");
            Assert(exif.Summary.Contains("1600") && exif.Summary.Contains("5 s"), "EXIF strip lost values.");
            new WpfImageCodec().Encode(Sky(32), path);
            var missing = PhotoExif.Read(path);
            Assert(missing.WhiteBalance is null && !missing.WhiteBalanceSummary.Contains("Auto"), "Missing white balance must not be invented as automatic.");
            Assert(missing.CapturedAt is null && missing.Iso == 0 && missing.Summary.Contains("—"), "Missing EXIF must not use file modification date.");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    static Task TestPreviewCacheAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            var cache = new PreviewFrameCache(codec);
            var paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            foreach (var path in paths)
            {
                codec.Encode(Sky(32), path);
            }

            var first = cache.Get(paths[0]);
            Assert(ReferenceEquals(first, cache.Get(paths[0])), "Repeated preview read did not reuse its pixels.");
            foreach (var path in paths.Skip(1))
            {
                cache.Get(path);
            }

            Assert(!ReferenceEquals(first, cache.Get(paths[0])), "Preview cache must evict old frames instead of retaining the sequence.");
            codec.Encode(Sky(40), paths[0]);
            File.SetLastWriteTimeUtc(paths[0], DateTime.UtcNow.AddSeconds(2));
            Assert(cache.Get(paths[0]).Width == 40, "Preview cache returned stale data after the file changed.");
            var large = new PixelBuffer(2400, 1600, new byte[2400 * 1600 * 4]);
            codec.Encode(large, paths[0]);
            var reduced = codec.DecodePreview(paths[0]);
            Assert(reduced.Width == 2200 && reduced.Height == 1467, "Reduced preview dimensions must match the normalized mask geometry.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }

        return Task.CompletedTask;
    }

    static async Task TestCorrectionPipelineAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            PixelBuffer first = Sky(), middle = Sky(), last = Sky();
            SetPixel(first, 90, 90, 150);
            SetPixel(last, 95, 90, 160);
            for (int x = 10; x <= 50; x++)
            {
                SetPixel(middle, x, 25, 100);
            }

            codec.Encode(first, paths[0]);
            codec.Encode(middle, paths[1]);
            codec.Encode(last, paths[2]);
            List<List<TrailCandidate>> analysis = await new TrailAnalysisService(codec).AnalyzeAsync(paths, null, CancellationToken.None);
            Assert(analysis[0].Count == 0 && analysis[2].Count == 0 && analysis[1].Count > 0, "Unexpected endpoint analysis.");
            Assert(analysis[1].All(t => !t.IsEnabled), "Isolated detection should require review.");
            foreach (TrailCandidate t in analysis[1])
            {
                t.IsEnabled = true;
            }

            ImageFrame[] frames = paths.Select((p, i) => new ImageFrame { FilePath = p, Trails = analysis[i], TrailsAnalyzed = true, TrailPreviousPath = i > 0 ? paths[i - 1] : null, TrailNextPath = i < 2 ? paths[i + 1] : null }).ToArray();
            var coordinator = new StackingCoordinator(codec);
            PixelBuffer clean = await coordinator.StackAsync(paths, null, null, CancellationToken.None, corrections: frames);
            PixelBuffer interiorOnly = await coordinator.StackAsync(paths, null, null, CancellationToken.None, corrections: frames, options: new StackOptions { UseEndpointsAsReferences = true });
            Assert(interiorOnly.Pixels.SequenceEqual(Sky().Pixels), "Reference-only endpoints must clean the middle photo without adding their own bright pixels.");
            var reverseOutput = new CumulativeOutput(codec, new CumulativeOptions(directory));
            PixelBuffer reverseClean = await coordinator.StackAsync(paths, null, null, CancellationToken.None, corrections: frames, options: new StackOptions { ReverseOrder = true }, cumulative: reverseOutput);
            Assert(reverseClean.Pixels.SequenceEqual(clean.Pixels) && StackingCoordinator.GetAnalysisState(paths, frames) == TrailAnalysisState.Current, "Reverse stacking must preserve temporal correction and original analysis neighbors.");
            PixelBuffer plain = await coordinator.StackAsync(paths, null, null, CancellationToken.None);
            Assert(clean.Pixels[(25 * 128 + 20) * 4] == 20 && plain.Pixels[(25 * 128 + 20) * 4] == 100, "Opt-in correction failed.");
            Assert(clean.Pixels[(90 * 128 + 90) * 4] == 150 && clean.Pixels[(90 * 128 + 95) * 4] == 160, "Endpoint content was lost.");
            await AssertCorrectedCometAsync(paths, frames, coordinator);
            frames[1].TrailNextPath = "stale.png";
            bool rejected = false;
            try
            {
                await coordinator.StackAsync(paths, null, null, CancellationToken.None, corrections: frames);
            }
            catch (InvalidOperationException)
            {
                rejected = true;
            }

            Assert(rejected, "Stale review was accepted.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static async Task TestAnalysisProgressAsync()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "static.png");
            var codec = new WpfImageCodec();
            codec.Encode(Sky(32), path);
            var updates = new List<TrailAnalysisProgress>();
            var service = new TrailAnalysisService(codec);
            var result = await service.AnalyzeAsync(Enumerable.Repeat(path, 900).ToArray(), new InlineProgress<TrailAnalysisProgress>(updates.Add), CancellationToken.None);
            Assert(result.Count == 900 && result.All(r => r.Count == 0), "Large sequence did not complete correctly.");
            Assert(updates[0].Phase == TrailAnalysisPhase.Reading && updates[0].Completed == 0, "Missing progress before the first decode.");
            Assert(updates.Count(p => p.Phase == TrailAnalysisPhase.Reading) == 900, "Missing per-image read progress.");
            Assert(updates.Any(p => p.Phase == TrailAnalysisPhase.CheckingContinuity), "Missing continuity progress.");
            Assert(updates.Count(p => p.Phase == TrailAnalysisPhase.Detecting && p.FrameTrails is not null) == 898, "Per-frame results must be published during detection, before completion.");
            Assert(updates[^1].Phase == TrailAnalysisPhase.Completed && updates[^1].Completed == 900, "Missing completion progress.");
            Assert(updates.Zip(updates.Skip(1)).All(p => p.First.Completed <= p.Second.Completed), "Progress went backwards.");
            using var cancellation = new CancellationTokenSource();
            bool canceled = false;
            try
            {
                await service.AnalyzeAsync(["missing-a.jpg", "missing-b.jpg", "missing-c.jpg"], new InlineProgress<TrailAnalysisProgress>(_ => cancellation.Cancel()), cancellation.Token);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }

            Assert(canceled, "The initial progress callback could not cancel before file access.");
            using var continuityCancellation = new CancellationTokenSource();
            canceled = false;
            try
            {
                await service.AnalyzeAsync([path, path, path], new InlineProgress<TrailAnalysisProgress>(p =>
                {
                    if (p.Phase == TrailAnalysisPhase.CheckingContinuity)
                    {
                        continuityCancellation.Cancel();
                    }
                }), continuityCancellation.Token);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }

            Assert(canceled, "Cancellation during continuity checking was ignored.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static async Task TestTrailGapsAsync()
    {
        var a = new TrailCandidate
        {
            X1 = .1,
            X2 = .3,
            Y1 = .2,
            Y2 = .2,
            Radius = .002
        };
        var b = new TrailCandidate
        {
            X1 = .32,
            X2 = .5,
            Y1 = .2,
            Y2 = .2,
            Radius = .002
        };
        var parallel = new TrailCandidate
        {
            X1 = .1,
            X2 = .5,
            Y1 = .25,
            Y2 = .25,
            Radius = .002
        };
        var crossing = new TrailCandidate
        {
            X1 = .3,
            X2 = .3,
            Y1 = .1,
            Y2 = .4,
            Radius = .002
        };
        Assert(TemporalTrailCleaner.MergeFragments([a, b, parallel, crossing], 100, 100).Count == 3, "Only collinear pieces with a small gap should merge.");
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 5).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            for (int i = 0; i < 5; i++)
            {
                var image = Sky();
                if (i > 0 && i < 4)
                {
                    DrawGapTestSegment(i, image);
                }

                codec.Encode(image, paths[i]);
            }

            Assert(TemporalTrailCleaner.Detect(codec.Decode(paths[1]), codec.Decode(paths[2]), codec.Decode(paths[3])).Count == 0, "Fixture should be below the ordinary threshold.");
            var results = await new TrailAnalysisService(codec).AnalyzeAsync(paths, null, CancellationToken.None);
            Assert(results[2].Count == 1 && results[2][0].HasTemporalSupport && results[2][0].IsEnabled, "Faint middle segment should be recovered using both neighbouring trajectories.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static Task TestReviewControlsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                // Load resources without invoking the production startup, windows or logging.
                var app = new System.Windows.Application
                {
                    ShutdownMode = System.Windows.ShutdownMode.OnExplicitShutdown
                };
                LoadTestResources(app);
                TestDevelopUi();
                TestRemoveFramesFromStack();
                AssertConfirmationThemes(app);
                AssertExportControls(app);
                var vm = new StarTrailStudio.App.ViewModels.MainWindowViewModel(new WpfImageCodec(), new ReviewVersionDialogs(), new ProjectSessionService(), new ThemeService(), new LanguageService());
                AssertUntitledProject(vm);
                AssertNativePicker();
                var candidate = new TrailCandidate
                {
                    X1 = .2,
                    Y1 = .3,
                    X2 = .4,
                    Y2 = .35,
                    Radius = .002,
                    IsEnabled = false
                };
                var review = new StarTrailStudio.App.ViewModels.TrailCandidateViewModel(candidate, 1, () =>
                {
                });
                vm.SelectedTrails.Add(review);
                var window = new StarTrailStudio.App.MainWindow
                {
                    DataContext = vm
                };
                AssertCropRequiresAlignment(vm);
                var root = (System.Windows.FrameworkElement)window.Content;
                root.Measure(new System.Windows.Size(1440, 790));
                root.Arrange(new System.Windows.Rect(0, 0, 1440, 790));
                root.UpdateLayout();
                System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() =>
                {
                }, System.Windows.Threading.DispatcherPriority.DataBind);
                var optionSections = Descendants(root).OfType<System.Windows.Controls.Expander>().ToArray();
                Assert(optionSections[0].Header?.ToString() == "Histograma RGB" && optionSections[1].Header?.ToString() == "Revelado · Básicos" && optionSections.Take(2).All(s => s.IsExpanded), "Histogram and development must come first and start expanded.");
                foreach (var section in optionSections.Take(2))
                {
                    section.IsExpanded = false;
                }

                CaptureToolPanelThemes(app, root, optionSections);
                TestTrailSelectionOnUiThread();
                TestGlobalStarSelectionOnUiThread();
                AssertCandidateEditing(Descendants, vm, candidate, review, root);
                AssertProcessingCommandStates(vm, window);
                foreach (string language in new[]
                {
                    "es",
                    "en"
                }

                )
                {
                    new LanguageService().Apply(language);
                    AssertLocalizedReviewCommands(window);
                }

                AssertTimelapseLayout(vm, root);
                window.Close();
                TestImageViewportOnUiThread(window);
                TestNativePhotoZoomOnUiThread();
                TestImportPreviewOnUiThread();
                TestAutomaticPreparationOnUiThread();
                app.Shutdown();
                completion.SetResult();
            }
            catch (Exception ex)
            {
                completion.SetException(ex);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    static void TestTrailSelectionOnUiThread()
    {
        var vm = new StarTrailStudio.App.ViewModels.MainWindowViewModel(new WpfImageCodec(), new DialogService(), new ProjectSessionService(), new ThemeService(), new LanguageService());
        var confirmed = new TrailCandidate
        {
            Kind = TrailKind.Aircraft,
            HasTemporalSupport = true,
            IsEnabled = false
        };
        var uncertain = new TrailCandidate
        {
            Kind = TrailKind.Satellite,
            HasTemporalSupport = false,
            IsEnabled = false
        };
        var frame = new ImageFrame
        {
            FilePath = "selection-test.png",
            Trails = [confirmed, uncertain]
        };
        vm.Frames.Add(new StarTrailStudio.App.ViewModels.FrameItemViewModel(frame));
        Assert(!uncertain.IsEnabled && !confirmed.IsEnabled, "Initial candidate selection was changed.");
        vm.SelectAllTrailsCommand.Execute(null);
        Assert(vm.RemoveAircraft && vm.RemoveSatellites && vm.RemoveAsteroids && vm.RemoveUnknownTrails && confirmed.IsEnabled && uncertain.IsEnabled, "All did not select all filters and candidates.");
        AssertTypeSelection(vm, confirmed, frame);
        AssertSelectionLocked(vm, confirmed, uncertain, frame);
    }

    static void TestImageViewportOnUiThread(StarTrailStudio.App.MainWindow window)
    {
        AssertViewportCommands(window);
        var viewer = new StarTrailStudio.App.Controls.ImageViewport();
        var scroll = (System.Windows.Controls.ScrollViewer)viewer.Children[0];
        var image = (System.Windows.Controls.Image)scroll.Content;
        var codec = new WpfImageCodec();
        void Layout()
        {
            viewer.Measure(new System.Windows.Size(500, 300));
            viewer.Arrange(new System.Windows.Rect(0, 0, 500, 300));
            viewer.UpdateLayout();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() =>
            {
            }, System.Windows.Threading.DispatcherPriority.ContextIdle);
            viewer.UpdateLayout();
        }

        viewer.ToggleZoom(new System.Windows.Point(.5, .5));
        Assert(!viewer.IsActualSize, "Empty viewer should not zoom.");
        viewer.Source = codec.ToBitmapSource(new PixelBuffer(2400, 1600, new byte[2400 * 1600 * 4]));
        Layout();
        Assert(image.ActualWidth <= 500 && image.ActualHeight <= 300 && scroll.ScrollableWidth == 0 && scroll.ScrollableHeight == 0, "Fit mode should display the whole photo without scrollbars.");
        double fitPercent = viewer.ZoomPercentage;
        Assert(fitPercent > 0 && fitPercent < 100, "Fit percentage must reflect the displayed scale.");
        viewer.NativePixelWidth = 4800;
        Assert(Math.Abs(viewer.ZoomPercentage - fitPercent / 2) < .001, "Fit percentage should use original photo dimensions, not the reduced preview.");
        AssertNativeViewportAndPan(Layout, viewer, scroll, image, codec);
        void ClickImage(int count)
        {
            var down = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
            {
                RoutedEvent = System.Windows.UIElement.MouseLeftButtonDownEvent
            };
            typeof(System.Windows.Input.MouseButtonEventArgs).GetProperty("ClickCount")!.SetValue(down, count);
            image.RaiseEvent(down);
            image.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = System.Windows.UIElement.MouseLeftButtonUpEvent });
        }

        AssertViewportZoomControls(ClickImage, Layout, viewer, scroll);
        viewer.FitToWindow();
        Assert(!window.AllowDrop && ((System.Windows.Controls.Border)window.FindName("FrameDropTarget")).AllowDrop, "Only the frames panel should accept file drops.");
        foreach (string name in new[]
        {
            "ZoomInButton",
            "ZoomOutButton",
            "ActualSizeButton",
            "FitButton"
        }

        )
        {
            Assert(((System.Windows.Controls.Button)window.FindName(name)).ToolTip is not null, "Viewer toolbar actions need explanatory tooltips.");
        }

        AssertViewportResetAndDoubleClick(Layout, ClickImage, viewer, image, codec);
    }

    static void TestNativePhotoZoomOnUiThread()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string path = Path.Combine(directory, "photo.png");
            codec.Encode(new PixelBuffer(2400, 1600, new byte[2400 * 1600 * 4]), path);
            var vm = new StarTrailStudio.App.ViewModels.MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
            void WaitForWidth(int width)
            {
                var frame = new System.Windows.Threading.DispatcherFrame();
                var elapsed = System.Diagnostics.Stopwatch.StartNew();
                var timer = new System.Windows.Threading.DispatcherTimer
                {
                    Interval = TimeSpan.FromMilliseconds(10)
                };
                timer.Tick += (_, _) =>
                {
                    if (vm.PreviewImage?.PixelWidth == width || elapsed.Elapsed > TimeSpan.FromSeconds(20))
                    {
                        frame.Continue = false;
                    }
                };
                timer.Start();
                try
                {
                    System.Windows.Threading.Dispatcher.PushFrame(frame);
                }
                finally
                {
                    timer.Stop();
                }

                Assert(vm.PreviewImage?.PixelWidth == width, $"Expected a {width}px photo, got {vm.PreviewImage?.PixelWidth}: {vm.StatusText}");
            }

            vm.SelectedFrame = new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = path });
            WaitForWidth(2200);
            vm.IsActualSize = true;
            WaitForWidth(2400);
            vm.IsActualSize = false;
            WaitForWidth(2400);
            AssertNativePreviewCache(vm);
            vm.Frames.Add(vm.SelectedFrame);
            var stacking = vm.StackFullResolutionAsync();
            var stackFrame = new System.Windows.Threading.DispatcherFrame();
            _ = stacking.ContinueWith(_ => stackFrame.Continue = false, TaskScheduler.Default);
            System.Windows.Threading.Dispatcher.PushFrame(stackFrame);
            stacking.GetAwaiter().GetResult();
            var stacked = vm.PreviewImage;
            Assert(stacked?.PixelWidth == 2400 && !vm.IsBusy, "Native-resolution stack did not complete.");
            // Exercise the same view-model entry point used by export after stacking.
            // Any progress report here means the native stack was rendered a second time.
            int exportRenderUpdates = 0;
            var exportResultTask = vm.GetStackResultAsync(new[] { path }, null, new InlineProgress<StackProgress>(_ => exportRenderUpdates++), CancellationToken.None);
            // The cached master is float RGB: conversion to display pixels remains asynchronous.
            // Zero render progress below verifies that no source is decoded or stacked again.
            var exportResult = exportResultTask.GetAwaiter().GetResult();
            Assert(exportResult.Width == 2400 && exportRenderUpdates == 0, "Export rendered the completed native stack again.");
            vm.IsActualSize = true;
            vm.IsActualSize = false;
            AssertStackPreviewSamples(vm, stacked!);
            AssertFinalFrameBrowsing(vm, stacked);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static void TestImportPreviewOnUiThread()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 4).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            foreach (string path in paths)
            {
                codec.Encode(Sky(32), path);
            }

            var vm = new StarTrailStudio.App.ViewModels.MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
            bool earlyPreview = false;
            bool navigatedDuringImport = false;
            codec.Encode(Sky(40), paths[1]);
            var values = new List<double>();
            vm.PropertyChanged += (_, e) =>
            {
                if (e.PropertyName == nameof(vm.PreviewImage) && vm.PreviewImage is not null && vm.IsBusy && vm.Frames.Count < paths.Length)
                {
                    earlyPreview = true;
                }

                if (e.PropertyName == nameof(vm.ProgressValue))
                {
                    values.Add(vm.ProgressValue);
                }

                if (e.PropertyName == nameof(vm.ProgressValue) && vm.Frames.Count == 2 && !navigatedDuringImport)
                {
                    AssertBrowsingDuringImport(vm, ref navigatedDuringImport);
                }
            };
            var operation = vm.ImportDroppedPathsAsync(paths);
            var frame = new System.Windows.Threading.DispatcherFrame();
            _ = operation.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
            System.Windows.Threading.Dispatcher.PushFrame(frame);
            operation.GetAwaiter().GetResult();
            AssertImportCompletion(vm, earlyPreview, navigatedDuringImport, values);
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    static void TestAutomaticPreparationOnUiThread()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 4).Select(i => Path.Combine(directory, $"{i}.png")).ToArray();
            foreach (string path in paths)
            {
                codec.Encode(Sky(32), path);
            }

            var vm = new StarTrailStudio.App.ViewModels.MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
            foreach (string path in paths)
            {
                vm.Frames.Add(new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = path }));
            }

            vm.IsBusy = true;
            try
            {
                T Complete<T>(Task<T> task)
                {
                    if (!task.IsCompleted)
                    {
                        var frame = new System.Windows.Threading.DispatcherFrame();
                        _ = task.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
                        System.Windows.Threading.Dispatcher.PushFrame(frame);
                    }

                    return task.GetAwaiter().GetResult();
                }

                ImageFrame[]? Prepare(string[] included, CancellationToken token = default) => Complete(vm.PrepareCorrectionsAsync(included, token));
                Assert(Prepare(paths) is null && vm.Frames.All(f => !f.Model.TrailsAnalyzed), "Disabled correction must not trigger detection.");
                AssertEndpointReferencePreferences(vm);
                AssertPreparationCancellation(Prepare, paths, vm);
                bool browsedDuringDetection = false;
                vm.PropertyChanged += (_, change) =>
                {
                    AssertBrowsingDuringDetection(vm, ref browsedDuringDetection, change);
                };
                ImageFrame[] frames = Prepare(paths)!;
                Assert(browsedDuringDetection && !vm.CanBrowse && ReferenceEquals(vm.SelectedFrame, vm.Frames[^1]), "Detection must preserve the selected photo and restore the stacking navigation state.");
                Assert(StackingCoordinator.GetAnalysisState(paths, frames) == TrailAnalysisState.Current, "Missing detection was not prepared automatically.");
                AssertCorrectedPreviewAvailability(vm);
                Assert(StackingCoordinator.GetAnalysisState(paths.Select(p => p.ToUpperInvariant()).ToArray(), frames) == TrailAnalysisState.Current, "Windows path casing incorrectly invalidated the analysis.");
                Assert(File.Exists(Path.Combine(directory, "recovery.stproj")), "Automatic analysis was not saved.");
                AssertReviewedCorrectionSnapshots(included => Prepare(included), paths, vm);
                string[] changed = [paths[0], paths[2], paths[3]];
                ImageFrame[] refreshed = Prepare(changed)!;
                Assert(StackingCoordinator.GetAnalysisState(changed, refreshed) == TrailAnalysisState.Current, "Changed selection was not reanalyzed.");
                PixelBuffer stack = Complete(new StackingCoordinator(codec).StackAsync(changed, 2200, null, CancellationToken.None, corrections: refreshed));
                Assert(stack.Pixels.SequenceEqual(Sky(32).Pixels), "Prepared analysis could not be stacked.");
                bool rejected = false;
                try
                {
                    Prepare([paths[0], paths[1]]);
                }
                catch (InvalidOperationException)
                {
                    rejected = true;
                }

                Assert(rejected, "Insufficient references silently bypassed correction.");
                AssertFutureTrailSelection(included => Prepare(included), codec, paths, vm);
            }
            finally
            {
                vm.IsBusy = false;
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }

    private static void AssertBrowsingDuringDetection(MainWindowViewModel vm, ref bool browsedDuringDetection, PropertyChangedEventArgs change)
    {
        if (change.PropertyName != nameof(vm.CanBrowse) || !vm.CanBrowse || browsedDuringDetection)
        {
            return;
        }

        browsedDuringDetection = true;
        Assert(vm.IsBusy && !vm.CanEdit, "Detection navigation must keep editing disabled.");
        var selected = vm.Frames[^1];
        var previousImage = vm.PreviewImage;
        vm.SelectedFrame = selected;
        var wait = new System.Windows.Threading.DispatcherFrame();
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(10)
        };
        timer.Tick += (_, _) =>
        {
            if ((vm.PreviewImage is not null && !ReferenceEquals(previousImage, vm.PreviewImage)) || elapsed.Elapsed.TotalSeconds > 10)
            {
                wait.Continue = false;
            }
        };
        timer.Start();
        try
        {
            System.Windows.Threading.Dispatcher.PushFrame(wait);
        }
        finally
        {
            timer.Stop();
        }

        Assert(vm.PreviewImage is not null && !ReferenceEquals(previousImage, vm.PreviewImage) && ReferenceEquals(vm.SelectedFrame, selected), "Selecting a photo during detection did not update the viewer.");
    }

    private static void AssertBrowsingDuringImport(MainWindowViewModel vm, ref bool navigatedDuringImport)
    {
        Assert(vm.CanBrowse && !vm.CanEdit, "Import must permit browsing without enabling processing controls.");
        vm.SelectedFrame = vm.Frames[1];
        var browsing = new System.Windows.Threading.DispatcherFrame();
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var timer = new System.Windows.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(10)
        };
        timer.Tick += (_, _) =>
        {
            if (vm.PreviewImage?.PixelWidth == 40 || elapsed.Elapsed.TotalSeconds > 5)
            {
                browsing.Continue = false;
            }
        };
        timer.Start();
        System.Windows.Threading.Dispatcher.PushFrame(browsing);
        timer.Stop();
        navigatedDuringImport = vm.IsBusy && vm.PreviewImage?.PixelWidth == 40;
        Assert(navigatedDuringImport, "Selecting an imported photo must update the viewer while import is still busy.");
    }

    private static void AssertLocalizedReviewCommands(MainWindow window)
    {
        Assert(window.TryFindResource("DetectTrails") is string && window.TryFindResource("TrailHelp") is string, "Missing localized cleaning resources.");
        AssertViewportCommands(window);
    }

    private static void AssertViewportCommands(MainWindow window)
    {
        var menu = (System.Windows.Controls.Menu)window.FindName("MainMenu");
        Assert(menu.Items.Count == 5, "Menu must expose File, Edit, Process, View and Help.");
        string[] resources = ["MenuFile", "MenuEdit", "MenuProcess", "MenuView", "MenuHelp"];
        for (int i = 0; i < resources.Length; i++)
        {
            Assert(Equals(((System.Windows.Controls.MenuItem)menu.Items[i]).Header, window.FindResource(resources[i])), "Menu header must use its localized resource: " + resources[i]);
        }
        var file = (System.Windows.Controls.MenuItem)menu.Items[0];
        var edit = (System.Windows.Controls.MenuItem)menu.Items[1];
        var view = (System.Windows.Controls.MenuItem)menu.Items[3];
        Assert(edit.Items.Count == 1 && ReferenceEquals(((System.Windows.Controls.MenuItem)edit.Items[0]).Command, System.Windows.Input.ApplicationCommands.Undo), "Edit must expose the existing Undo command.");
        var vm = (StarTrailStudio.App.ViewModels.MainWindowViewModel)window.DataContext;
        Assert(ReferenceEquals(((System.Windows.Controls.MenuItem)file.Items[0]).Command, vm.NewProjectCommand) && ReferenceEquals(FindMenu(window, "ProcessStackMenuItem").Command, vm.StackCommand), "Menus must use the existing commands.");
        Assert(view.Items.Count == 5 && ((MenuItem)view.Items[3]).Items.Count == 3 && ((MenuItem)view.Items[4]).Items.Count == 2, "View must retain theme and language alongside module and zoom.");
        var help = (MenuItem)menu.Items[4];
        Assert(help.Items.Count == 3 && ReferenceEquals(help.Items[2], window.FindName("AboutMenuItem")), "About must be accessible from Help.");
        Assert(((MenuItem)help.Items[0]).Command == System.Windows.Input.ApplicationCommands.Help, "The guide must be available directly from Help.");
        Assert(window.InputBindings.OfType<System.Windows.Input.KeyBinding>().Any(k => k.Key == System.Windows.Input.Key.F1 && k.Command == System.Windows.Input.ApplicationCommands.Help), "F1 must open the guide.");
        Assert(window.InputBindings.OfType<System.Windows.Input.KeyBinding>().Any(k => k.Key == System.Windows.Input.Key.F5 && ReferenceEquals(k.Command, vm.StackCommand)), "Stack shortcut must execute the same command as the menu.");
    }

    private static void AssertScrollBarDragging(ExportDialog export)
    {
        foreach (var orientation in new[]
        {
            System.Windows.Controls.Orientation.Vertical,
            System.Windows.Controls.Orientation.Horizontal
        }

        )
        {
            var bar = new System.Windows.Controls.Primitives.ScrollBar
            {
                Orientation = orientation,
                Maximum = 100,
                ViewportSize = 20,
                Value = 30
            };
            var controlHost = new System.Windows.Controls.Border
            {
                Child = bar
            };
            export.Content = controlHost;
            var size = orientation == System.Windows.Controls.Orientation.Vertical ? new System.Windows.Size(14, 200) : new System.Windows.Size(200, 14);
            controlHost.Measure(size);
            controlHost.Arrange(new System.Windows.Rect(size));
            controlHost.UpdateLayout();
            var handle = (System.Windows.Controls.Primitives.Thumb)bar.Template.FindName("Handle", bar);
            Assert(handle is not null, "Dark scrollbar did not use the themed thumb.");
            handle!.RaiseEvent(new System.Windows.Controls.Primitives.DragDeltaEventArgs(orientation == System.Windows.Controls.Orientation.Horizontal ? 10 : 0, orientation == System.Windows.Controls.Orientation.Vertical ? 10 : 0) { RoutedEvent = System.Windows.Controls.Primitives.Thumb.DragDeltaEvent });
            Assert(bar.Value > 30, "Themed scrollbar dragging must move in the correct direction.");
        }
    }

    private static void AssertConfirmationThemes(Application app)
    {
        foreach (string dialogLanguage in new[]
        {
            "en",
            "es"
        }

        )
        {
            foreach (string dialogTheme in new[]
            {
                "Light",
                "Dark"
            }

            )
            {
                AssertConfirmationTheme(app, dialogLanguage, dialogTheme);
                AssertAboutDialog(dialogLanguage);
            }
        }
    }

    private static void AddDiffuseTransient(int i, PixelBuffer frame)
    {
        if (i == 2)
        {
            for (int x = 365; x < 370; x++)
            {
                foreach (int y in new[]
                {
                    100,
                    140
                }

                )
                {
                    SetPixel(frame, x, y, 50);
                    frame.Pixels[(y * 512 + x) * 4 + 2] = 220;
                }
            }
        }
    }

    private static void AddAircraftFlashes(int i, PixelBuffer frame)
    {
        // A broad compact transient and a faint wide streak are not aircraft tracks.
        if (i == 1)
        {
            for (int x = 40; x < 100; x++)
            {
                for (int y = 200; y < 250; y++)
                {
                    SetPixel(frame, x, y, 180);
                }
            }

            for (int x = 40; x < 240; x++)
            {
                for (int y = 294; y <= 306; y++)
                {
                    SetPixel(frame, x, y, 40);
                }
            }
        }
    }

    private static void AddBroadAircraftTrail(PixelBuffer frame, int start, int end)
    {
        for (int x = start; x < end; x++)
        {
            for (int y = 94; y <= 106; y++)
            {
                SetPixel(frame, x, y, 200);
                if (y < 99)
                {
                    int p = (y * 512 + x) * 4;
                    frame.Pixels[p] = frame.Pixels[p + 1] = 50;
                }
            }
        }
    }

    private static void AddStationaryForeground(PixelBuffer previous, PixelBuffer current, PixelBuffer next)
    {
        foreach (PixelBuffer image in new[]
        {
            previous,
            current,
            next
        }

        )
        {
            for (int y = 80; y < 128; y++)
            {
                for (int x = 0; x < 128; x++)
                {
                    SetPixel(image, x, y, (byte)(30 + x % 20));
                }
            }

            for (int x = 10; x < 100; x++)
            {
                SetPixel(image, x, 95, 90);
            }

            SetPixel(image, 80, 15, 220);
        }
    }

    private static void ReportSampleFrames(string[] args, string[] paths, WpfImageCodec codec, List<List<TrailCandidate>> analysis, List<string> report)
    {
        for (int i = 0; i < paths.Length; i++)
        {
            string line = $"{Path.GetFileName(paths[i])}: {analysis[i].Count} candidates, {analysis[i].Count(t => t.IsEnabled)} enabled " + string.Join("; ", analysis[i].Select(t => $"{(t.IsEnabled ? "+" : "?")}{t.Kind}({t.X1:F3},{t.Y1:F3})-({t.X2:F3},{t.Y2:F3})"));
            Console.WriteLine(line);
            report.Add(line);
            if (args[0] is "--analyze" or "--candidates")
            {
                continue;
            }

            PixelBuffer original = codec.Decode(paths[i], TemporalTrailCleaner.AnalysisDimension);
            codec.Encode(TemporalTrailCleaner.Overlay(original, analysis[i]), Path.Combine(args[2], $"{i:00}-mask.jpg"));
            if (i > 0 && i < paths.Length - 1)
            {
                codec.Encode(TemporalTrailCleaner.Correct(codec.Decode(paths[i - 1], 2200), original, codec.Decode(paths[i + 1], 2200), analysis[i]), Path.Combine(args[2], $"{i:00}-clean.jpg"));
            }
        }
    }

    private static async Task<int> ReviewSamples(string[] args)
    {
        string[] paths = Directory.GetFiles(args[1], "*.jpg").Where(p => !Path.GetFileName(p).StartsWith("StarTrailStudio_", StringComparison.OrdinalIgnoreCase)).OrderBy(p => p, StringComparer.OrdinalIgnoreCase).ToArray();
        Directory.CreateDirectory(args[2]);
        var codec = new WpfImageCodec();
        List<List<TrailCandidate>> analysis = await new TrailAnalysisService(codec).AnalyzeAsync(paths, null, CancellationToken.None);
        if (args[0] == "--candidates")
        {
            for (int i = 1; i < paths.Length - 1; i++)
            {
                analysis[i] = TemporalTrailCleaner.Detect(codec.Decode(paths[i - 1], 2200), codec.Decode(paths[i], 2200), codec.Decode(paths[i + 1], 2200), includeShortCandidates: true);
            }
        }

        var report = new List<string>();
        ReportSampleFrames(args, paths, codec, analysis, report);
        await File.WriteAllLinesAsync(Path.Combine(args[2], "detections.txt"), report);
        if (args[0] is "--analyze" or "--candidates")
        {
            return 0;
        }

        ImageFrame[] models = paths.Select((p, i) => new ImageFrame { FilePath = p, TrailsAnalyzed = true, Trails = analysis[i], TrailPreviousPath = i > 0 ? paths[i - 1] : null, TrailNextPath = i + 1 < paths.Length ? paths[i + 1] : null }).ToArray();
        var stacker = new StackingCoordinator(codec);
        codec.Encode(await stacker.StackAsync(paths, 2200, null, CancellationToken.None), Path.Combine(args[2], "stack-original.jpg"));
        codec.Encode(await stacker.StackAsync(paths, 2200, null, CancellationToken.None, corrections: models), Path.Combine(args[2], "stack-clean.jpg"));
        if (args[0] == "--samples-full")
        {
            int i = paths.Length / 2;
            PixelBuffer current = codec.Decode(paths[i]);
            PixelBuffer corrected = TemporalTrailCleaner.Correct(codec.Decode(paths[i - 1]), current, codec.Decode(paths[i + 1]), analysis[i]);
            codec.Encode(corrected, Path.Combine(args[2], "full-resolution-clean.jpg"), 95);
            Console.WriteLine($"Full-resolution correction: {corrected.Width} x {corrected.Height}");
        }

        return 0;
    }

    private static int ReviewGaps(string[] args)
    {
        var codec = new WpfImageCodec();
        var input = codec.Decode(args[1]);
        int radius = args.Length > 3 ? int.Parse(args[3]) : Math.Clamp((int)Math.Round(Math.Max(input.Width, input.Height) * 6d / 2200), 1, 24);
        var watch = System.Diagnostics.Stopwatch.StartNew();
        var result = TrailGapFiller.Fill(input, radius);
        int changed = 0, maximum = 0, maximumIndex = 0;
        long totalChange = 0;
        for (int p = 0; p < input.Pixels.Length; p += 4)
        {
            int delta = Math.Max(result.Pixels[p] - input.Pixels[p], Math.Max(result.Pixels[p + 1] - input.Pixels[p + 1], result.Pixels[p + 2] - input.Pixels[p + 2]));
            if (delta > 0)
            {
                changed++;
                totalChange += delta;
            }

            if (delta > maximum)
            {
                maximum = delta;
                maximumIndex = p / 4;
            }
        }

        codec.Encode(result, args[2]);
        Console.WriteLine($"Gap fill {input.Width}x{input.Height}, radius {radius}: {watch.Elapsed.TotalSeconds:F2}s");
        Console.WriteLine($"Changed {changed} pixels ({changed * 100d / (input.Width * input.Height):F3}%), mean increase {totalChange / (double)(input.Width * input.Height):F4}, max {maximum} at ({maximumIndex % input.Width},{maximumIndex / input.Width}).");
        return 0;
    }

    private static void PrepareSelectionPropagationFixture(WpfImageCodec codec, string[] paths, MainWindowViewModel vm)
    {
        foreach (string file in paths)
        {
            codec.Encode(Sky(), file);
        }

        var trailImage = Sky();
        for (int x = 10; x <= 60; x++)
        {
            SetPixel(trailImage, x, 25, 130);
        }

        codec.Encode(trailImage, paths[1]);
        vm.SelectAllTrailsCommand.Execute(null);
        foreach (var item in vm.Frames)
        {
            item.Model.TrailsAnalyzed = false;
        }
    }

    private static void AssertCorrectedPreviewAvailability(MainWindowViewModel vm)
    {
        Assert(!vm.CanShowCorrectedPreview, "Last photo must not offer correction without a following neighbor.");
        vm.SelectedFrame = vm.Frames[1];
        Assert(vm.CanShowCorrectedPreview, "Analyzed interior photo must offer correction.");
        vm.ShowCorrectedPreview = true;
        vm.Frames[0].IsIncluded = false;
        Assert(!vm.CanShowCorrectedPreview && !vm.ShowCorrectedPreview, "Stale neighbors must disable corrected preview.");
        vm.Frames[0].IsIncluded = true;
        Assert(vm.CanShowCorrectedPreview, "Restoring analyzed neighbors must allow correction.");
        vm.SelectedFrame = vm.Frames[0];
        Assert(!vm.CanShowCorrectedPreview, "First photo must not offer correction.");
        vm.SelectedFrame = new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = "" }, isFinalImage: true);
        Assert(!vm.CanShowCorrectedPreview, "Stack result must not offer individual-photo correction.");
        vm.SelectedFrame = vm.Frames[1];
        vm.ShowCorrectedPreview = false;
    }

    private static void AssertCandidateEditing(Func<DependencyObject, IEnumerable<DependencyObject>> Descendants, MainWindowViewModel vm, TrailCandidate candidate, TrailCandidateViewModel review, FrameworkElement root)
    {
        var checkbox = Descendants(root).OfType<System.Windows.Controls.CheckBox>().Single(c => Equals(c.Content, review.Label));
        Assert(checkbox.IsChecked == false && !vm.RemoveNonStellarTrails, "Correction should be opt-in.");
        checkbox.SetCurrentValue(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, true);
        checkbox.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)!.UpdateSource();
        Assert(candidate.IsEnabled, "Review checkbox did not update the saved candidate.");
        var kindSelector = Descendants(root).OfType<System.Windows.Controls.ComboBox>().First(c => c.SelectedValue is TrailKind);
        Assert(kindSelector.SelectedItem is StarTrailStudio.App.ViewModels.TrailKindOption { Name: "Sin clasificar" }, "Classification selector must have a non-empty localized initial selection.");
        kindSelector.SetCurrentValue(System.Windows.Controls.Primitives.Selector.SelectedValueProperty, TrailKind.Asteroid);
        kindSelector.GetBindingExpression(System.Windows.Controls.Primitives.Selector.SelectedValueProperty)!.UpdateSource();
        Assert(candidate.Kind == TrailKind.Asteroid, "Manual trail classification was not applied.");
        Assert(review.Label == "#1" && review.Icon == "☄" && review.Details.Contains("inicio"), "Candidate should have a compact number and explanatory coordinate tooltip.");
        kindSelector.IsDropDownOpen = true;
        root.UpdateLayout();
        var popup = (System.Windows.Controls.Primitives.Popup)kindSelector.Template.FindName("PART_Popup", kindSelector);
        Assert(popup.Child is System.Windows.Controls.Border dropdown && dropdown.Background is System.Windows.Media.SolidColorBrush background && background.Color != System.Windows.Media.Colors.White, "Candidate dropdown must use the active theme instead of white.");
        kindSelector.IsDropDownOpen = false;
    }

    private static void CaptureToolPanelThemes(Application app, FrameworkElement root, Expander[] optionSections)
    {
        foreach (string panelTheme in new[]
        {
            "Dark",
            "Light"
        }

        )
        {
            app.Resources.MergedDictionaries[2] = new System.Windows.ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/StarTrailStudio;component/Themes/{panelTheme}.xaml")
            };
            root.UpdateLayout();
            AssertSectionContrast(optionSections);
            var capture = new System.Windows.Media.Imaging.RenderTargetBitmap(1440, 790, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            capture.Render(root);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(capture));
            using var output = File.Create($"artifacts/options-panel-{panelTheme.ToLowerInvariant()}.png");
            encoder.Save(output);
        }

        app.Resources.MergedDictionaries[2] = new System.Windows.ResourceDictionary
        {
            Source = ThemeUri("Dark")
        };
        foreach (var section in optionSections.Take(2))
        {
            section.IsExpanded = true;
        }
    }

    private static void AssertEndpointReferencePreferences(MainWindowViewModel vm)
    {
        vm.RemoveNonStellarTrails = true;
        Assert(vm.CanUseEndpointsAsReferences && vm.UseEndpointsAsReferences, "Reference-only endpoints should default to checked and be available with correction and enough photos.");
        vm.UseEndpointsAsReferences = true;
        vm.RemoveNonStellarTrails = false;
        Assert(vm.UseEndpointsAsReferences && !vm.CanUseEndpointsAsReferences, "Disabling correction must disable reference-only endpoints while preserving the preference.");
        vm.RemoveNonStellarTrails = true;
        vm.UseEndpointsAsReferences = true;
        vm.Frames[0].IsIncluded = vm.Frames[1].IsIncluded = false;
        Assert(vm.UseEndpointsAsReferences && !vm.CanUseEndpointsAsReferences, "Fewer than three included photos must disable reference-only endpoints while preserving the preference.");
        vm.Frames[0].IsIncluded = vm.Frames[1].IsIncluded = true;
    }

    private static IEnumerable<System.Windows.DependencyObject> Descendants(System.Windows.DependencyObject parent)
    {
        yield return parent;
        for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(parent); i++)
        {
            foreach (var child in Descendants(System.Windows.Media.VisualTreeHelper.GetChild(parent, i)))
            {
                yield return child;
            }
        }
    }

    private static void AssertViewportResetAndDoubleClick(Action Layout, Action<int> ClickImage, StarTrailStudio.App.Controls.ImageViewport viewer, Image image, WpfImageCodec codec)
    {
        viewer.Source = null;
        Layout();
        Assert(!viewer.IsActualSize, "Clearing the photo should clear zoom.");
        Assert(viewer.ZoomPercentage == 0, "Empty viewer should clear its percentage.");
        Assert(image.ToolTip is null && !System.Windows.Controls.ToolTipService.GetIsEnabled(image), "Zoom tooltips should be disabled.");
        viewer.NativePixelWidth = 0;
        viewer.Source = codec.ToBitmapSource(Sky(32));
        Layout();
        Assert(Numeric.NearlyEqual(viewer.ZoomPercentage, 100) && image.ActualWidth <= 32, "Fit must not enlarge past native size or report over 100%.");
        Assert(image.Cursor == System.Windows.Input.Cursors.Hand, "A small photo fitted at 100% should display a hand cursor.");
        ClickImage(1);
        Assert(!viewer.IsActualSize && Numeric.NearlyEqual(viewer.ZoomPercentage, 100), "Clicking a photo already fitted at 100% must not change its scale or mode.");
        viewer.Source = codec.ToBitmapSource(new PixelBuffer(2400, 1600, new byte[2400 * 1600 * 4]));
        Layout();
        ClickImage(1); // First click in fit mode.
        ClickImage(2); // Second click of the same gesture must not immediately zoom out.
        Assert(viewer.IsActualSize, "Double-clicking a fitted photo should not undo the initial zoom.");
        ClickImage(1);
        ClickImage(2);
        Assert(!viewer.IsActualSize, "A subsequent double click should return to fit.");
    }

    private static void CaptureExportThemes(Application app, ExportDialog export, FrameworkElement exportRoot)
    {
        foreach (string theme in new[]
        {
            "Dark",
            "Light",
            "Dark"
        }

        )
        {
            app.Resources.MergedDictionaries[2] = new System.Windows.ResourceDictionary
            {
                Source = new Uri($"pack://application:,,,/StarTrailStudio;component/Themes/{theme}.xaml")
            };
            Assert(Equals(export.Background, app.FindResource("WindowBackgroundBrush")), "Export window must paint the theme background, not a white native window behind light text.");
            Assert(Equals(export.Foreground, app.FindResource("PrimaryTextBrush")), "Export foreground did not follow the theme.");
            exportRoot.UpdateLayout();
            var visual = new System.Windows.Media.DrawingVisual();
            using (var drawing = visual.RenderOpen())
            {
                var bounds = new System.Windows.Rect(0, 0, 674, 561);
                drawing.DrawRectangle(export.Background, null, bounds);
            }

            var screenshot = new System.Windows.Media.Imaging.RenderTargetBitmap(674, 561, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            screenshot.Render(visual);
            screenshot.Render(exportRoot);
            var screenshotEncoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            screenshotEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(screenshot));
            using var stream = File.Create($"artifacts/export-{theme.ToLowerInvariant()}-validation.png");
            screenshotEncoder.Save(stream);
        }
    }

    private static void LoadTestResources(Application app)
    {
        foreach (string resource in new[]
        {
            "Resources/Strings.es.xaml",
            "Themes/Base.xaml",
            "Themes/Dark.xaml"
        }

        )
        {
            app.Resources.MergedDictionaries.Add(new System.Windows.ResourceDictionary { Source = new Uri($"pack://application:,,,/StarTrailStudio;component/{resource}") });
        }
    }

    private static void AssertSelectionLocked(MainWindowViewModel vm, TrailCandidate confirmed, TrailCandidate uncertain, ImageFrame frame)
    {
        vm.SelectNoTrailsCommand.Execute(null);
        Assert(!vm.RemoveAircraft && !vm.RemoveSatellites && !vm.RemoveAsteroids && !vm.RemoveUnknownTrails && MainWindowViewModel.EffectiveTrails(frame).All(t => !t.IsEnabled), "None must exclude all candidates from processing.");
        Assert(!confirmed.IsEnabled && !uncertain.IsEnabled, "None must deselect every candidate.");
        vm.RemoveSatellites = true;
        uncertain.IsEnabled = false;
        Assert(!uncertain.IsEnabled && !confirmed.IsEnabled, "Individual selection changed another candidate.");
        vm.IsBusy = true;
        Assert(!vm.SelectAllTrailsCommand.CanExecute(null) && !vm.SelectNoTrailsCommand.CanExecute(null), "Selection actions must be disabled during processing.");
        vm.SelectAllTrailsCommand.Execute(null);
        Assert(!vm.RemoveAircraft, "Selection changed during processing.");
        vm.IsBusy = false;
    }

    private static void AssertTypeSelection(MainWindowViewModel vm, TrailCandidate confirmed, ImageFrame frame)
    {
        var review = new StarTrailStudio.App.ViewModels.TrailCandidateViewModel(confirmed, 1, () =>
        {
        });
        vm.SelectedTrails.Add(review);
        vm.RemoveAircraft = false;
        Assert(!review.IsEnabled && !confirmed.IsEnabled, "Unchecking a type must deselect its candidates.");
        Assert(MainWindowViewModel.EffectiveTrails(frame).All(t => t.Kind != TrailKind.Aircraft || !t.IsEnabled), "Excluded aircraft reached correction.");
        vm.RemoveAircraft = true;
        Assert(review.IsEnabled && confirmed.IsEnabled, "Reenabling a type did not restore individual review.");
        var secondAircraft = new TrailCandidate
        {
            Kind = TrailKind.Aircraft,
            IsEnabled = false
        };
        frame.Trails.Add(secondAircraft);
        Assert(vm.AircraftSelection is null, "Individual exceptions must show a mixed type selection.");
        var typeCheck = new StarTrailStudio.App.Controls.SelectionCheckBox();
        System.Windows.Data.BindingOperations.SetBinding(typeCheck, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty, new System.Windows.Data.Binding(nameof(vm.AircraftSelection)) { Source = vm, Mode = System.Windows.Data.BindingMode.TwoWay });
        Assert(typeCheck.IsChecked is null, "Type checkbox did not display mixed selection.");
        ((System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.ToggleButtonAutomationPeer(typeCheck)).Toggle();
        typeCheck.GetBindingExpression(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)!.UpdateSource();
        Assert(vm.AircraftSelection == true && confirmed.IsEnabled && secondAircraft.IsEnabled, "Clicking a mixed type must select every candidate.");
        confirmed.IsEnabled = false;
        vm.SelectAllTrailsCommand.Execute(null);
        Assert(confirmed.IsEnabled, "Repeated All did not restore a manually deselected trail.");
    }

    private static void AssertNativeViewportAndPan(Action Layout, ImageViewport viewer, ScrollViewer scroll, Image image, WpfImageCodec codec)
    {
        viewer.ToggleZoom(new System.Windows.Point(.6, .4));
        Layout();
        var dpi = System.Windows.Media.VisualTreeHelper.GetDpi(viewer);
        Assert(Math.Abs(image.ActualWidth * dpi.DpiScaleX - 4800) <= 1 && Math.Abs(image.ActualHeight * dpi.DpiScaleY - 3200) <= 1, "100% should use native dimensions while the original photo loads.");
        Assert(Numeric.NearlyEqual(viewer.ZoomPercentage, 100), "Actual-size zoom should report 100%.");
        Assert(scroll.ComputedHorizontalScrollBarVisibility == System.Windows.Visibility.Visible && scroll.ComputedVerticalScrollBarVisibility == System.Windows.Visibility.Visible, "Zoom should expose both scrollbars.");
        Assert(Math.Abs((scroll.HorizontalOffset + scroll.ViewportWidth / 2) / image.ActualWidth - .6) < .01 && Math.Abs((scroll.VerticalOffset + scroll.ViewportHeight / 2) / image.ActualHeight - .4) < .01, "Zoom should center on the clicked location.");
        viewer.Source = codec.ToBitmapSource(new PixelBuffer(3600, 2400, new byte[3600 * 2400 * 4]));
        Layout();
        Assert(Math.Abs((scroll.HorizontalOffset + scroll.ViewportWidth / 2) / image.ActualWidth - .6) < .01, "Loading the native photo should preserve the zoom focus.");
        double oldX = scroll.HorizontalOffset, oldY = scroll.VerticalOffset;
        viewer.BeginPan(new System.Windows.Point(200, 150));
        viewer.PanTo(new System.Windows.Point(160, 120));
        Layout();
        Assert(Math.Abs(scroll.HorizontalOffset - oldX - 40) < 1 && Math.Abs(scroll.VerticalOffset - oldY - 30) < 1, "Dragging should move the viewport in both directions.");
        viewer.EndPan();
        viewer.PanTo(new System.Windows.Point(0, 0));
        Layout();
        Assert(Math.Abs(scroll.HorizontalOffset - oldX - 40) < 1 && viewer.IsActualSize, "Releasing the mouse must stop panning without zooming out.");
        Assert(image.Cursor == System.Windows.Input.Cursors.Hand, "Zoomed photo should display a hand cursor.");
    }

    private static void AssertViewportZoomControls(Action<int> ClickImage, Action Layout, ImageViewport viewer, ScrollViewer scroll)
    {
        ClickImage(1);
        Assert(viewer.IsActualSize, "Single click while zoomed must not return to fit mode.");
        ClickImage(2);
        Layout();
        Assert(!viewer.IsActualSize && scroll.HorizontalOffset == 0 && scroll.VerticalOffset == 0 && scroll.ComputedHorizontalScrollBarVisibility != System.Windows.Visibility.Visible && scroll.ComputedVerticalScrollBarVisibility != System.Windows.Visibility.Visible, "Double click should restore fit mode.");
        double fitted = viewer.ZoomPercentage;
        viewer.ZoomIn();
        Layout();
        Assert(viewer.ZoomPercentage > fitted && viewer.IsActualSize, "Zoom in must enlarge from the current fit scale.");
        double enlarged = viewer.ZoomPercentage;
        viewer.ZoomOut();
        Layout();
        Assert(viewer.ZoomPercentage < enlarged, "Zoom out must reduce the current scale.");
        for (int i = 0; i < 30; i++)
        {
            viewer.ZoomIn();
        }

        Assert(Numeric.NearlyEqual(viewer.ZoomPercentage, 800), "Zoom must be bounded at 800%.");
        viewer.ShowActualSize();
        Layout();
        Assert(Numeric.NearlyEqual(viewer.ZoomPercentage, 100) && viewer.IsActualSize, "Actual size must reset an existing manual zoom to 100%.");
        viewer.FitToWindow();
        Layout();
        Assert(!viewer.IsActualSize && Math.Abs(viewer.ZoomPercentage - fitted) < .001, "Fit button must restore the full image.");
        viewer.ShowActualSize();
        Layout();
        Assert(Numeric.NearlyEqual(viewer.ZoomPercentage, 100) && viewer.IsActualSize, "Actual size must also work from fit mode.");
    }

    private static void AssertNativePreviewCache(MainWindowViewModel vm)
    {
        var cachedPhoto = vm.PreviewImage;
        // Fast successive clicks must not leave a late full-resolution result in fit mode.
        vm.IsActualSize = true;
        vm.IsActualSize = false;
        var pending = vm.LoadSelectedPreviewAsync(vm.SelectedFrame!, false);
        var dispatcherFrame = new System.Windows.Threading.DispatcherFrame();
        _ = pending.ContinueWith(_ => dispatcherFrame.Continue = false, TaskScheduler.Default);
        System.Windows.Threading.Dispatcher.PushFrame(dispatcherFrame);
        pending.GetAwaiter().GetResult();
        Assert(!vm.IsActualSize && ReferenceEquals(vm.PreviewImage, cachedPhoto), "Zoom should reuse the decoded native image.");
    }

    private static void AssertFinalFrameBrowsing(MainWindowViewModel vm, BitmapSource? stacked)
    {
        var final = vm.DisplayFrames[^1];
        Assert(final.IsFinalImage && ReferenceEquals(vm.SelectedFrame, final) && !final.IsIncluded && vm.Frames.Count == 1, "Final result must be selected at the end without becoming an input frame.");
        vm.SelectedFrame = vm.Frames[0];
        var photoLoad = vm.LoadSelectedPreviewAsync(vm.SelectedFrame, false);
        var photoWait = new System.Windows.Threading.DispatcherFrame();
        _ = photoLoad.ContinueWith(_ => photoWait.Continue = false, TaskScheduler.Default);
        System.Windows.Threading.Dispatcher.PushFrame(photoWait);
        photoLoad.GetAwaiter().GetResult();
        Assert(!ReferenceEquals(vm.PreviewImage, stacked), "Selecting an original did not restore its preview.");
        vm.SelectedFrame = final;
        Assert(vm.PreviewImage!.PixelWidth == stacked!.PixelWidth && vm.PreviewImage.PixelHeight == stacked.PixelHeight, "Final result was not retained after browsing originals.");
        vm.SetFinalImage(new PixelBuffer(1, 1, [10, 20, 30, 255]));
        Assert(vm.DisplayFrames.Count(f => f.IsFinalImage) == 2 && vm.PreviewImage?.PixelWidth == 1, "Repeated stacking must retain both completed versions.");
        vm.Frames.Add(new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = "later.png" }));
        Assert(ReferenceEquals(vm.DisplayFrames[^2], final) && vm.DisplayFrames[^1].IsFinalImage, "Newly imported frames must precede completed versions.");
        Assert(vm.CreateDocument().Frames.Count == 2, "Final result leaked into the project input frames.");
        vm.Frames.Clear();
        Assert(vm.DisplayFrames.Count == 0, "Clearing the project must remove the previous final result.");
    }

    private static void AssertImportCompletion(MainWindowViewModel vm, bool earlyPreview, bool navigatedDuringImport, List<double> values)
    {
        Assert(earlyPreview, "The first photo should be visible before import finishes.");
        Assert(navigatedDuringImport && vm.SelectedFrame == vm.Frames[1], "Import completion must preserve the user's selected photo.");
        Assert(values.Any(v => v > 0 && v < 100) && Numeric.NearlyEqual(vm.ProgressValue, 100) && !vm.IsProgressIndeterminate && !vm.IsBusy, "Import must report real progress and finish determinate at 100%.");
        Assert(vm.Frames.Count == 4, "Import lost frames.");
    }

    private static void AssertReviewedCorrectionSnapshots(Func<string[], ImageFrame[]?> Prepare, string[] paths, MainWindowViewModel vm)
    {
        var reviewed = new TrailCandidate
        {
            IsEnabled = false,
            Radius = .002
        };
        vm.Frames[1].Model.Trails.Add(reviewed);
        var reused = Prepare(paths)!;
        Assert(!reused[1].Trails.Single().IsEnabled && Numeric.NearlyEqual(reused[1].Trails.Single().Radius, reviewed.Radius) && !reviewed.IsEnabled, "Valid review was overwritten.");
        var uncertain = new TrailCandidate
        {
            Kind = TrailKind.Asteroid,
            HasTemporalSupport = false,
            IsEnabled = false
        };
        vm.Frames[1].Model.Trails.Add(uncertain);
        uncertain.IsEnabled = reviewed.IsEnabled = true;
        Assert(!reused[1].Trails.Single().IsEnabled, "Changing the review mutated an in-flight correction snapshot.");
        vm.IsBusy = false;
        vm.RemoveAsteroids = false;
        Assert(Prepare(paths)![1].Trails.All(t => t.Kind != TrailKind.Asteroid || !t.IsEnabled), "Disabled trail kinds must not reach correction.");
        vm.RemoveAsteroids = true;
        Assert(Prepare(paths)![1].Trails.Any(t => t.Kind == TrailKind.Asteroid && t.IsEnabled), "Reenabling a type must retain its individual selection.");
        uncertain.IsEnabled = false;
        Assert(!uncertain.IsEnabled, "Uncertain default must be reversible.");
    }

    private static void AssertFutureTrailSelection(Func<string[], ImageFrame[]?> Prepare, WpfImageCodec codec, string[] paths, MainWindowViewModel vm)
    {
        PrepareSelectionPropagationFixture(codec, paths, vm);
        var allDetected = Prepare(paths)!.SelectMany(f => f.Trails).ToArray();
        Assert(allDetected.Length > 0 && allDetected.All(t => t.IsEnabled), "Selecting All before detection must enable every newly detected candidate.");
        vm.SelectNoTrailsCommand.Execute(null);
        foreach (var item in vm.Frames)
        {
            item.Model.TrailsAnalyzed = false;
        }

        var noneDetected = Prepare(paths)!.SelectMany(f => f.Trails).ToArray();
        Assert(noneDetected.Length > 0 && noneDetected.All(t => !t.IsEnabled), "Selecting None must also apply to future detections.");
    }

    private static async Task<int> RunRegressionTestsAsync(string[] args)
    {
        if (args is ["--preset-tests"]) { await RunPresetTestsAsync(); Console.WriteLine("Preset tests passed."); return 0; }
        if (args is ["--undo-tests"]) { await RunUndoTestsAsync(); Console.WriteLine("Undo tests passed."); return 0; }
        if (args is ["--develop-selection-tests" or "--regional-sync-tests"])
        {
            await RunDevelopSelectionTestsAsync(args[0] == "--regional-sync-tests");
            Console.WriteLine("Development selection tests passed.");
            return 0;
        }
        if (args is ["--sky-mask-review", var skyInput, var skyOutput]) { SkyMaskBoundaryTests.Review(skyInput, skyOutput); return 0; }
        var tests = new (string Name, Func<Task> Run)[]
        {
            ("Studio projects preserve legacy defaults and new settings", StudioTests.Persistence),
            ("Linear TIFF roundtrip retains more than 8-bit precision", StudioTests.Precision),
            ("Parallel image work covers odd row counts and observes cancellation", ParallelImageTests.Run),
            ("Deflicker preserves ramps and masks respect brush operations", StudioTests.Photometry),
            ("Improved stacking rejects ground transients and preserves stellar RGB", StudioTests.Stack),
            ("Sky noise reduction aligns untracked stars and preserves trails and ground", SkyNoiseTests.Run),
            ("Basic development preserves linear precision and settings", DevelopTests.Run),
            ("RAW import accepts Sony and Canon files and routes reads through LibRaw", RawImportTests.Run),
            ("RAW capture temperature preserves appearance and metadata provenance", RawTemperatureTests.Run),
            ("Stellar reconstruction requires evidence and protects ground", StudioTests.Reconstruction),
            ("H.264 MP4 has correct frame count, duration and cancellation cleanup", StudioTests.Video),
            ("Timelapse sequences preserve order, originals and completed frames on cancellation or failure", TimelapseExportTests.Run),
            ("Timelapse modes respect ranges, expiry, heads and fixed crop", StudioTests.Sequence),
            ("Timelapse throughput preserves exact linear samples and luminosity curves", TimelapseThroughputTests.Run),
            ("Linear registration compensates camera translation and establishes common crop", StudioTests.Alignment),
            ("Missing-frame reconstruction improves known Gaussian trails without inflating width", StudioTests.MissingFrames),
            ("Gap filling follows arbitrary angles without cross-linking parallel trails or foreground edges", GapFillerRegressionTests.Run),
            ("Reference-only endpoints are omitted in both orders, comet modes and cumulative output", EndpointReferenceTests.Run),
            ("Cumulative native output respects intervals, reverse order, comet and cancellation", CumulativeStackTests.Run),
            ("Native stack is reused for export and invalidated by source, settings and mask changes", StackResultCacheTests.Run),
            ("Light pollution preserves stellar signal, foreground and consistent sequence output", LightPollutionTests.Run),
            ("Lighten chooses the brightest channel values", TestLightenAsync),
            ("Foreground registration preserves stellar motion and rejects featureless scenes", ProcessingOptionsTests.Alignment),
            ("Gap filling bridges short colored ridges without altering isolated stars", ProcessingOptionsTests.Gaps),
            ("Stacking options apply to preview, export and comet stacks", ProcessingOptionsTests.Pipeline),
            ("Comet fading preserves heads, symmetry, alpha and input pixels", TestCometAsync),
            ("Comet pipeline fades a moving star and retains the static background", TestCometPipelineAsync),
            ("200-frame comet previews retain exposure from the first progress update", TestCometProgressAsync),
            ("Photographic EXIF fields are read independently of focal length", TestPhotoExifAsync),
            ("Embedded white balance distinguishes development from capture and relative temperature", WhiteBalanceTests.Run),
            ("Preview cache reuses frames, evicts old entries and detects file changes", TestPreviewCacheAsync),
            ("Broad aircraft tracks in two frames are detected without accepting diffuse patches", TestBroadAircraftAsync),
            ("Short tracks require sustained motion and reject isolated or drifting star residuals", TestShortTracksAsync),
            ("Project document APIs validate arguments synchronously and report IO errors asynchronously", ProjectDocumentStoreTests.Run),
            ("Project documents survive a JSON round-trip", TestProjectRoundTripAsync),
            ("PNG files decode, stack and encode end-to-end", TestImagePipelineAsync),
            ("Optional stellar detection follows the selection during stacking", TestOptionalStarDetectionAsync),
            ("Stellar removal preserves transient tracks, originals and linear precision", TestStarRemovalAsync),
            ("Faint stellar sources and diffuse halos are removed without changing transient tracks", TestFaintStarRemovalAsync),
            ("Temporal detection finds multiple trails and preserves static detail", TestTrailDetectionAsync),
            ("Correction respects masks, disabled candidates and originals", TestTrailCorrectionAsync),
            ("Correction pipeline preserves endpoints and rejects stale analysis", TestCorrectionPipelineAsync),
            ("Analysis reports progress across 900 frames and cancels before reading", TestAnalysisProgressAsync),
            ("Fragment merging and weak-frame recovery preserve trajectory", TestTrailGapsAsync),
            ("WPF review controls load and update candidate selection", TestReviewControlsAsync)
        }.Concat(IncrementalStackingTests.Cases()).Concat(TimelapseStatusCases()).Concat(StackingFlowUiCases()).Concat(StackingFlowTests.Cases()).Concat(PerformanceEquivalenceTests.Cases()).Concat(LinearInputPerformanceTests.Cases()).Concat(SigmaRejectionTests.Cases()).Concat(StackCompositionTests.Cases()).Concat(DevelopMaskBatchCases()).Concat(StackStatusCases()).Concat(RegionalStackingCases()).Concat(StackVersionCases()).Concat(SliderResetTestCases()).Concat(CorrectionToggleTestCases()).Concat(JpegTemperatureTests.Cases()).Concat(SkyVegetationTests.Cases()).Concat(PriorityProcessingTests.Cases()).Concat(TimelapseAnimationTests.Cases()).Concat(ProjectSecurityTests.Cases()).ToArray();
        return await RunSelectedCasesAsync(tests, args);
    }

    private static void DrawGapTestSegment(int i, PixelBuffer image)
    {
        for (int x = 10 + (i - 1) * 20; x <= 30 + (i - 1) * 20; x++)
        {
            SetPixel(image, x, 25, i == 2 ? (byte)26 : (byte)100);
        }
    }

    private static void DrawShortTrackStars(int i, PixelBuffer frame)
    {
        for (int k = 0; k < 6; k++)
        {
            SetPixel(frame, 140 - i * 6 - k, 30 + i * 6 + k, 160);
            SetPixel(frame, 180 + i + k, 180, 160); // Stellar drift, not a satellite.
            if (i == 3)
            {
                SetPixel(frame, 30 + k, 210, 160); // Isolated short flash.
            }

            SetPixel(frame, 20 + i * 14 + k, 100 + (i % 2) * 20, 160); // Inconsistent trajectory.
        }
    }

    private static void AssertTimelapseLayout(MainWindowViewModel vm, FrameworkElement root)
    {
        vm.IsTimelapse = true;
        vm.SpanishCommand.Execute(null);
        root.Measure(new System.Windows.Size(1440, 790));
        root.Arrange(new System.Windows.Rect(0, 0, 1440, 790));
        root.UpdateLayout();
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() =>
        {
        }, System.Windows.Threading.DispatcherPriority.DataBind);
        var studio = Descendants(root).OfType<StarTrailStudio.App.Controls.StudioControls>().First(c => c.Video);
        Assert(studio.Content is System.Windows.Controls.Grid, "Timelapse module did not build its controls.");
        AssertTimelapseSections(studio, vm, root);
        var studioScreenshot = new System.Windows.Media.Imaging.RenderTargetBitmap(1440, 790, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        studioScreenshot.Render(root);
        var studioEncoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        studioEncoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(studioScreenshot));
        using (var studioStream = File.Create("artifacts/timelapse-ui-validation.png"))
        {
            studioEncoder.Save(studioStream);
        }

        vm.IsTimelapse = false;
        AssertSkyNoiseControls(root, vm);
    }

    private static void AssertProcessingCommandStates(MainWindowViewModel vm, MainWindow window)
    {
        string fixture = Path.Combine(Path.GetTempPath(), "StarTrailStudio-command-" + Guid.NewGuid().ToString("N") + ".png");
        new WpfImageCodec().EncodeLinear(new LinearImage(100, 100), fixture);
        vm.Frames.Add(new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = fixture }));
        Assert(!vm.StackCommand.CanExecute(null) && vm.ExportCommand.CanExecute(null), "One photograph must allow export but disable stacking.");
        var smallFrame = new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = fixture, PixelWidth = 100, PixelHeight = 100 });
        var largeFrame = new StarTrailStudio.App.ViewModels.FrameItemViewModel(new ImageFrame { FilePath = fixture, PixelWidth = 200, PixelHeight = 100 });
        vm.Frames.Add(smallFrame);
        vm.Frames.Add(largeFrame);
        Assert(vm.HasMixedIncludedDimensions && !vm.StackCommand.CanExecute(null), "Mixed dimensions must block processing.");
        largeFrame.IsIncluded = false;
        Assert(!vm.HasMixedIncludedDimensions && vm.StackCommand.CanExecute(null), "Excluding the incompatible size should unblock processing.");
        vm.IsBusy = true;
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() =>
        {
        }, System.Windows.Threading.DispatcherPriority.DataBind);
        Assert(((System.Windows.Controls.StackPanel)window.FindName("OperationActions")).Visibility == System.Windows.Visibility.Visible && !vm.StackCommand.CanExecute(null), "Busy state must show the banner and prevent concurrent stacking.");
        vm.IsBusy = false;
        System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() =>
        {
        }, System.Windows.Threading.DispatcherPriority.DataBind);
        Assert(((System.Windows.Controls.StackPanel)window.FindName("OperationActions")).Visibility == System.Windows.Visibility.Collapsed && vm.StackCommand.CanExecute(null), "Operation completion must restore controls and hide the banner.");
        File.Delete(fixture);
    }

    private static void AssertExportControls(Application app)
    {
        var export = new StarTrailStudio.App.ExportDialog(Path.GetTempPath(), "example", ImageExportFormat.Jpeg, 90);
        var exportRoot = (System.Windows.FrameworkElement)export.Content;
        exportRoot.Measure(new System.Windows.Size(674, 561));
        exportRoot.Arrange(new System.Windows.Rect(0, 0, 674, 561));
        exportRoot.UpdateLayout();
        var format = (System.Windows.Controls.ComboBox)export.FindName("FormatComboBox");
        Assert(format.Template.FindName("PART_Popup", format) is System.Windows.Controls.Primitives.Popup, "Export format popup was not created.");
        Assert(Equals(format.Foreground, app.FindResource("PrimaryTextBrush")), "Export selector must use the theme's readable foreground.");
        var quality = (System.Windows.Controls.Slider)export.FindName("QualitySlider");
        Assert(quality.Template.FindName("PART_Track", quality) is System.Windows.Controls.Primitives.Track, "Themed quality slider is missing its interactive track.");
        Directory.CreateDirectory("artifacts");
        CaptureExportThemes(app, export, exportRoot);
        AssertScrollBarDragging(export);
        var themedCheck = new System.Windows.Controls.CheckBox
        {
            IsThreeState = true
        };
        export.Content = themedCheck;
        themedCheck.Measure(new System.Windows.Size(100, 24));
        themedCheck.Arrange(new System.Windows.Rect(0, 0, 100, 24));
        var toggle = (System.Windows.Automation.Provider.IToggleProvider)new System.Windows.Automation.Peers.CheckBoxAutomationPeer(themedCheck).GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
        toggle.Toggle();
        Assert(themedCheck.IsChecked == true && ((System.Windows.UIElement)themedCheck.Template.FindName("Tick", themedCheck)).Visibility == System.Windows.Visibility.Visible, "Dark checkbox must show the checked state after activation.");
        toggle.Toggle();
        Assert(themedCheck.IsChecked is null && ((System.Windows.UIElement)themedCheck.Template.FindName("Mixed", themedCheck)).Visibility == System.Windows.Visibility.Visible, "Dark checkbox must retain its indeterminate state.");
        format.SelectedIndex = 1;
        Assert(!((System.Windows.FrameworkElement)export.FindName("JpegQualityPanel")).IsEnabled, "Changing format must still update JPEG-specific controls.");
        export.Close();
    }

    private static void AssertRestoredProject(ProjectDocument loaded)
    {
        Assert(loaded.Name == "Orion", "Project name was not preserved.");
        Assert(loaded.Frames.Count == 1, "Frame list was not preserved.");
        Assert(loaded.Stacking.FillGaps, "Stacking settings were not preserved.");
        Assert(loaded.Stacking.UseEndpointsAsReferences, "Reference-only endpoint preference was not preserved.");
        Assert(loaded.Stacking.ReverseOrder && loaded.Stacking.CumulativeEnabled && loaded.Stacking.CumulativeDirectory == "sequence-output" && loaded.Stacking.CumulativeFormat == "jpg" && loaded.Stacking.CumulativeEvery == 3, "Reverse and cumulative settings were not preserved.");
        Assert(loaded.Stacking.CometEnabled && loaded.Stacking.CometBothEnds && Numeric.NearlyEqual(loaded.Stacking.CometLength, 42), "Comet settings were not preserved.");
        AssertRestoredTrailReview(loaded);
    }

    private static void AssertNativePicker()
    {
        // Exercise the actual COM interface and event registration without opening a modal window.
        var nativePicker = (ImageSelectionDialog.IFileOpenDialog)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("DC1C5A9C-E88A-4DDE-A5A1-60F82A20AEF7"), true)!)!;
        try
        {
            nativePicker.GetOptions(out uint originalOptions);
            nativePicker.SetOptions(originalOptions | 0x200 | 0x40 | 0x1000 | 0x800);
            nativePicker.SetFileTypes(1, [new ImageSelectionDialog.Filter("Images", "*.jpg;*.png")]);
            var pickerEvents = new ImageSelectionDialog.SelectionEvents(nativePicker);
            nativePicker.Advise(pickerEvents, out uint cookie);
            try
            {
                pickerEvents.UpdateTitle(234);
            }
            finally
            {
                nativePicker.Unadvise(cookie);
            }
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.ReleaseComObject(nativePicker);
        }
    }

    private static void DrawAircraftFixture(int i, PixelBuffer frame)
    {
        if (i is 1 or 2)
        {
            int start = i == 1 ? 40 : 245, end = i == 1 ? 240 : 345;
            AddBroadAircraftTrail(frame, start, end);
            AddAircraftFlashes(i, frame);
            AddDiffuseTransient(i, frame);
        }
    }

    private static void AssertCropRequiresAlignment(MainWindowViewModel vm)
    {
        Assert(!vm.AlignFrames && !vm.CropToCommonArea, "Crop must start unchecked without alignment.");
        vm.CropToCommonArea = true;
        Assert(!vm.CropToCommonArea, "Crop cannot be enabled without alignment, including when loading an old project.");
        vm.AlignFrames = true;
        vm.CropToCommonArea = true;
        Assert(vm.CropToCommonArea, "Crop must be available with alignment.");
        vm.AlignFrames = false;
        Assert(!vm.CropToCommonArea, "Disabling alignment must uncheck crop.");
    }

    private static void AssertPreparationCancellation(Func<string[], CancellationToken, ImageFrame[]?> Prepare, string[] paths, MainWindowViewModel vm)
    {
        using (var canceled = new CancellationTokenSource())
        {
            canceled.Cancel();
            bool stopped = false;
            try
            {
                Prepare(paths, canceled.Token);
            }
            catch (OperationCanceledException)
            {
                stopped = true;
            }

            Assert(stopped && vm.Frames.All(f => !f.Model.TrailsAnalyzed), "Canceled analysis should not allow correction.");
        }
    }

    private static async Task AssertCorrectedCometAsync(string[] paths, ImageFrame[] frames, StackingCoordinator coordinator)
    {
        var cometUpdates = new List<StackProgress>();
        PixelBuffer cometClean = await coordinator.StackAsync(paths, 2200, new InlineProgress<StackProgress>(cometUpdates.Add), CancellationToken.None, corrections: frames, options: new StackOptions { CometEnabled = true, CometBothEnds = true });
        Assert(cometClean.Pixels[(25 * 128 + 20) * 4] == 20 && cometUpdates.Where(p => p.Preview is not null).All(p => p.Preview!.Pixels[(25 * 128 + 20) * 4] == 20), "The full-brightness comet anchor leaked an uncorrected trail into the stack.");
    }

    private static void AssertRestoredTrailReview(ProjectDocument loaded)
    {
        Assert(!loaded.Stacking.RemoveAsteroids && loaded.Frames[0].Trails[0].Kind == TrailKind.Asteroid, "Trail types and selection defaults were not preserved.");
        Assert(loaded.Stacking.RemoveNonStellarTrails && loaded.Frames[0].TrailsAnalyzed && !loaded.Frames[0].Trails.Single().IsEnabled && Numeric.NearlyEqual(loaded.Frames[0].Trails[0].X1, .1), "Trail review was not preserved.");
    }

    private static void PrintExif(string[] args)
    {
        System.Globalization.CultureInfo.CurrentUICulture = System.Globalization.CultureInfo.GetCultureInfo("es");
        foreach (string path in args.Skip(1))
        {
            Console.WriteLine($"{path}: {PhotoExif.Read(path).Summary}");
        }
    }

    private static void AssertConfirmationTheme(Application app, string dialogLanguage, string dialogTheme)
    {
        app.Resources.MergedDictionaries[0] = new System.Windows.ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/StarTrailStudio;component/Resources/Strings.{dialogLanguage}.xaml")
        };
        app.Resources.MergedDictionaries[2] = new System.Windows.ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/StarTrailStudio;component/Themes/{dialogTheme}.xaml")
        };
        var confirmation = new StarTrailStudio.App.NewProjectDialog();
        var confirmationRoot = (System.Windows.FrameworkElement)confirmation.Content;
        confirmationRoot.Measure(new System.Windows.Size(460, double.PositiveInfinity));
        confirmationRoot.Arrange(new System.Windows.Rect(new System.Windows.Point(), confirmationRoot.DesiredSize));
        confirmationRoot.UpdateLayout();
        var warning = (System.Windows.Controls.TextBlock)confirmation.FindName("WarningText");
        var cancel = (System.Windows.Controls.Button)confirmation.FindName("CancelButton");
        var confirm = (System.Windows.Controls.Button)confirmation.FindName("ConfirmButton");
        Assert(confirmation.Title == (dialogLanguage == "es" ? "Crear un proyecto nuevo" : "Create a new project") && warning.Text == (string)app.FindResource("NewProjectConfirmMessage") && Equals(confirm.Content, dialogLanguage == "es" ? "Crear nuevo" : "Create new"), "New-project dialog ignored the selected language.");
        Assert(Equals(confirmation.Background, app.FindResource("WindowBackgroundBrush")) && Equals(((System.Windows.Controls.Border)confirmationRoot).Background, app.FindResource("PanelBackgroundBrush")) && Equals(warning.Foreground, app.FindResource("PrimaryTextBrush")), "New-project dialog ignored the selected theme.");
        Assert(cancel.IsCancel && cancel.IsDefault && !confirm.IsDefault, "Confirmation must allow a safe default and Escape cancellation.");
        confirmation.Close();
    }
}

sealed class InlineProgress<T>(Action<T> report) : IProgress<T>
{
    public void Report(T value) => report(value);
}



