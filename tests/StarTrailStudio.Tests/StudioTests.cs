using System.Buffers.Binary;
using System.IO;
using System.Text;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class StudioTests
{
    public static Task Review(string directory, string output)
    {
        Directory.CreateDirectory(output);
        var paths = Directory.GetFiles(directory, "*.jpg").Where(p => !Path.GetFileName(p).StartsWith("StarTrailStudio_", StringComparison.OrdinalIgnoreCase)).Order().ToArray();
        var codec = new WpfImageCodec();
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var frames = new FramePipeline(codec, paths, null, new FramePreparation(false, null, 30), CancellationToken.None);
        Console.WriteLine($"Loaded metadata: {paths.Length} frames, {frames.Width} x {frames.Height}");
        var mask = new SkyMask
        {
            Polygon = [new(0, 0), new(1, 0), new(1, .55), new(0, .55)],
            Feather = .005
        };
        var renderer = new SequenceRenderer(frames, new() { Improved = true, Gaps = GapMethod.Advanced, MaximumGapSeconds = 90 }, mask, CancellationToken.None);
        var settings = new TimelapseSettings
        {
            Mode = TimelapseMode.Accumulative,
            Height = 0
        };
        var result = renderer.Render(settings.Select(paths.Length), paths.Length - 1, settings, true);
        double processingSeconds = clock.Elapsed.TotalSeconds;
        Console.WriteLine($"Render: {processingSeconds:F2} seconds");
        codec.EncodeLinear(result, Path.Combine(output, "improved.tiff"));
        codec.Encode(result.Resample(1200, Math.Max(1, (int)(1200d * result.Height / result.Width))).ToPixels(), Path.Combine(output, "improved-preview.jpg"));
        int filled = renderer.Reconstructed?.Count(v => v > 0) ?? 0;
        int groundChanged = 0;
        if (renderer.BeforeReconstruction is { } before)
        {
            codec.Encode(before.Resample(1200, Math.Max(1, (int)(1200d * before.Height / before.Width))).ToPixels(), Path.Combine(output, "before-fill-preview.jpg"));
            CountChangedGround(result, ref groundChanged, before);
        }

        long peak = System.Diagnostics.Process.GetCurrentProcess().PeakWorkingSet64;
        string report = $"Frames: {paths.Length}\nDimensions: {result.Width} x {result.Height}\nRender seconds: {processingSeconds:F2}\nTotal seconds (including TIFF): {clock.Elapsed.TotalSeconds:F2}\nPeak working set MiB: {peak / 1048576d:F1}\nReconstructed pixels: {filled}\nGround pixels changed by reconstruction: {groundChanged}\nMask: synthetic sky above normalized y=0.55, feather 0.005 (benchmark, not a scene segmentation).\n";
        File.WriteAllText(Path.Combine(output, "report.txt"), report);
        Console.WriteLine(report);
        Assert(groundChanged == 0, "Advanced filling changed ground.");
        return Task.CompletedTask;
    }

    private static void Assert(bool ok, string message)
    {
        if (!ok)
        {
            throw new InvalidOperationException(message);
        }
    }

    private static SkyMask FullSky() => new()
    {
        Polygon = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)],
        Feather = 0
    };
    public static async Task Persistence()
    {
        string dir = Path.Combine(Path.GetTempPath(), "studio-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            string file = Path.Combine(dir, "old.stproj");
            await File.WriteAllTextAsync(file, "{\"formatVersion\":1,\"name\":\"old\",\"stacking\":{\"fillGaps\":true,\"cometLength\":45}}");
            var store = new ProjectDocumentStore();
            var old = await store.LoadAsync(file);
            Assert(!old.Advanced.Improved && old.Advanced.Gaps == GapMethod.Off && old.Stacking.FillGaps && Numeric.NearlyEqual(old.Stacking.CometLength, 45), "Legacy defaults changed.");
            old.Sky = FullSky();
            old.Timelapse.Mode = TimelapseMode.Moving;
            old.Timelapse.Window = 7;
            old.Advanced.Gaps = GapMethod.Advanced;
            await store.SaveAsync(old, Path.Combine(dir, "new.stproj"));
            var loaded = await store.LoadAsync(Path.Combine(dir, "new.stproj"));
            Assert(loaded.Sky.IsDefined && loaded.Timelapse.Window == 7 && loaded.Advanced.Gaps == GapMethod.Advanced, "New settings not persisted.");
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    public static Task Precision()
    {
        string path = Path.Combine(Path.GetTempPath(), "precision-" + Guid.NewGuid() + ".tiff");
        try
        {
            var image = new LinearImage(1024, 2);
            for (int i = 0; i < image.Data.Length; i++)
            {
                image.Data[i] = LinearImage.ToLinear((10000 + i) / 65535d);
            }

            var codec = new WpfImageCodec();
            codec.EncodeLinear(image, path);
            var restored = codec.DecodeLinear(path);
            double error = image.Data.Zip(restored.Data, (a, b) => Math.Abs(a - b)).Max();
            Assert(error < .00003, $"16-bit roundtrip lost precision: {error}");
            Assert(restored.Data.Distinct().Count() > 1000, "TIFF decoded through an 8-bit intermediate.");
            var resized = restored.Resample(512, 1);
            Assert(resized.Width == 512 && resized.Height == 1, "Resize dimensions.");
        }
        finally
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public static Task Photometry()
    {
        double[] ramp = Enumerable.Range(0, 31).Select(i => i * .03 - 5).ToArray();
        Assert(TemporalPhotometry.Corrections(ramp, 5).Max(Math.Abs) < 1e-10, "Natural ramp was flattened.");
        double[] flicker = ramp.Select((v, i) => v + (i % 2 == 0 ? .25 : -.25)).ToArray();
        var corrections = TemporalPhotometry.Corrections(flicker, 5);
        double before = flicker.Zip(ramp, (a, b) => (a - b) * (a - b)).Average(), after = flicker.Select((v, i) => Math.Pow(v + corrections[i] - ramp[i], 2)).Average();
        Assert(after < before * .2, "Flicker was not reduced.");
        var mask = new SkyMask
        {
            Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)],
            Feather = 0
        };
        var pixels = SkyMaskRasterizer.Rasterize(mask, 40, 40);
        Assert(Numeric.NearlyEqual(pixels[5 * 40 + 20], 1) && pixels[35 * 40 + 20] == 0, "Sky/ground mask.");
        mask.Strokes.Add(new([new(.5, .2)], .1, true));
        pixels = SkyMaskRasterizer.Rasterize(mask, 40, 40);
        Assert(pixels[8 * 40 + 20] == 0, "Erase brush.");
        mask.Inverted = true;
        Assert(Numeric.NearlyEqual(SkyMaskRasterizer.Rasterize(mask, 40, 40)[8 * 40 + 20], 1), "Invert mask.");
        return Task.CompletedTask;
    }

    public static Task Stack()
    {
        VerifySignedStellarColor();
        var frames = Enumerable.Range(0, 9).Select(i =>
        {
            var f = new LinearImage(32, 16);
            Array.Fill(f.Data, .02f + (i % 2 == 0 ? .001f : -.001f));
            int p = (4 * 32 + 3 + i * 2) * 3;
            f.Data[p] = .6f;
            f.Data[p + 1] = .2f;
            f.Data[p + 2] = .1f;
            if (i == 4)
            {
                for (int c = 0; c < 3; c++)
                {
                    f.Data[(12 * 32 + 10) * 3 + c] = 1;
                }
            }

            return f;
        }).ToArray();
        float[] mask = Enumerable.Range(0, 32 * 16).Select(p => p / 32 < 8 ? 1f : 0f).ToArray();
        var result = LinearStacker.Stack(frames.Length, i => frames[i], mask, true);
        Assert(result.Data[(12 * 32 + 10) * 3] < .03, "Ground transient not rejected.");
        Assert(Math.Abs(result.Data[(4 * 32 + 3) * 3] - .6) < .005, "Stellar signal lost.");
        var faded = LinearStacker.Stack(frames.Length, i => frames[i], mask, false, i => (i + 1d) / 9);
        Assert(Math.Abs(faded.Data[(4 * 32 + 19) * 3] - .6) < 1e-5, "Comet head attenuated.");
        Assert(Numeric.NearlyEqual(frames[0].Data[(4 * 32 + 3) * 3], .6f), "Input modified.");
        return Task.CompletedTask;
    }

    private static void VerifySignedStellarColor()
    {
        var frames = Enumerable.Range(0, 9).Select(_ =>
        {
            var image = new LinearImage(1, 1);
            Array.Fill(image.Data, .2f);
            return image;
        }).ToArray();
        frames[4].Data[0] = .9f;
        frames[4].Data[1] = .1f;
        frames[4].Data[2] = .05f;
        var sky = LinearStacker.Stack(9, i => frames[i], [1], true);
        for (int c = 0; c < 3; c++)
        {
            Assert(Math.Abs(sky.Data[c] - frames[4].Data[c]) < 1e-6, "Selected star RGB was changed by channel clipping.");
        }
        var transition = LinearStacker.Stack(9, i => frames[i], [.5f], true);
        var comet = LinearStacker.Stack(9, i => frames[i], [1], true, _ => .5);
        var ground = LinearStacker.Stack(9, i => frames[i], [0], true);
        for (int c = 0; c < 3; c++)
        {
            float expected = (.2f + frames[4].Data[c]) / 2;
            Assert(Math.Abs(transition.Data[c] - expected) < 1e-6 && Math.Abs(comet.Data[c] - expected) < 1e-6, "Mask or comet blending changed stellar color.");
            Assert(Math.Abs(ground.Data[c] - .2f) < 1e-6, "Ground clipping retained a colored transient.");
        }
    }

    public static Task Reconstruction()
    {
        var a = Enumerable.Range(0, 12).Select(i => new StellarReconstruction.Star(20 + i % 4 * 35, 20 + i / 4 * 35, .5f, .25f, .1f, 1)).ToArray();
        var b = a.Select(s => s with { X = s.X + 6, Y = s.Y + 2 }).ToList();
        b.Add(new(5, 110, .6f, .3f, .1f, 1));
        var motion = StellarReconstruction.Match(a, b, 20, 1);
        Assert(motion is not null && motion.Inliers.Count == 12, "Known motion not recovered.");
        var image = new LinearImage(160, 130);
        var changed = new float[160 * 130];
        var sky = Enumerable.Repeat(1f, 160 * 130).ToArray();
        int count = StellarReconstruction.Fill(image, sky, motion!, 0, 0, changed);
        Assert(count > 0 && image.Luminance(21 * 160 + 23) > .1, "Measured gap not reconstructed.");
        Assert(changed[0] == 0, "Reconstruction outside observations.");
        Assert(StellarReconstruction.Match(a.Take(3).ToArray(), b, 20, 1) is null, "Insufficient evidence accepted.");
        Array.Clear(sky);
        Array.Clear(changed);
        var ground = new LinearImage(160, 130);
        StellarReconstruction.Fill(ground, sky, motion!, 0, 0, changed);
        Assert(ground.Data.All(v => v == 0), "Ground modified.");
        return Task.CompletedTask;
    }

    public static Task Video()
    {
        string dir = Path.Combine(Path.GetTempPath(), "video-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var frame = new LinearImage(128, 96);
            Array.Fill(frame.Data, .18f);
            string path = Path.Combine(dir, "video.mp4");
            using (var writer = new MediaFoundationVideoWriter(path, 128, 96, 25))
            {
                for (int i = 0; i < 10; i++)
                {
                    writer.Write(frame, CancellationToken.None);
                }

                writer.Complete(CancellationToken.None);
            }

            var bytes = File.ReadAllBytes(path);
            string text = Encoding.Latin1.GetString(bytes);
            Assert(text.Contains("ftyp") && text.Contains("moov") && text.Contains("avc1"), "Invalid H.264 MP4.");
            int stsz = text.IndexOf("stsz", StringComparison.Ordinal);
            Assert(stsz >= 0 && BinaryPrimitives.ReadInt32BigEndian(bytes.AsSpan(stsz + 12, 4)) == 10, "Video frame count.");
            int mdhd = text.IndexOf("mdhd", StringComparison.Ordinal);
            Assert(mdhd >= 0, "No media header.");
            double duration = BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(mdhd + 20, 4)) / (double)BinaryPrimitives.ReadUInt32BigEndian(bytes.AsSpan(mdhd + 16, 4));
            Assert(Math.Abs(duration - .4) < .002, $"Wrong duration {duration}.");
            using (var writer = new MediaFoundationVideoWriter(Path.Combine(dir, "cancel.mp4"), 128, 96, 25))
            {
                writer.Write(frame, CancellationToken.None);
            }

            Assert(!File.Exists(Path.Combine(dir, "cancel.mp4")) && Directory.GetFiles(dir, "*.partial.mp4").Length == 0, "Cancelled video leaked.");
            var nv12 = MediaFoundationVideoWriter.Nv12(new LinearImage(2, 2));
            Assert(nv12[0] == 16 && nv12[4] == 128, "NV12 black level.");
            using (var writer = new MediaFoundationVideoWriter(Path.Combine(dir, "software.mp4"), 128, 96, 25, false))
            {
                writer.Write(frame, CancellationToken.None);
                writer.Complete(CancellationToken.None);
                Assert(!writer.HardwareRequested, "Software path not selected.");
            }

            bool failed = false;
            try
            {
                using var bad = new MediaFoundationVideoWriter(Path.Combine(dir, "bad.mp4"), 127, 96, 25);
            }
            catch (ArgumentException)
            {
                failed = true;
            }

            Assert(failed && !File.Exists(Path.Combine(dir, "bad.mp4")), "Invalid encoder configuration created output.");
        }
        finally
        {
            Directory.Delete(dir, true);
        }

        return Task.CompletedTask;
    }

    public static Task Sequence()
    {
        string dir = Path.Combine(Path.GetTempPath(), "sequence-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var codec = new WpfImageCodec();
            var paths = new List<string>();
            for (int i = 0; i < 5; i++)
            {
                var f = new LinearImage(64, 48);
                Array.Fill(f.Data, .01f);
                f.Data[(10 * 64 + 10 + i * 6) * 3] = .8f;
                string path = Path.Combine(dir, $"{i}.tiff");
                codec.EncodeLinear(f, path);
                paths.Add(path);
            }

            var frames = new FramePipeline(codec, paths.ToArray(), null, new FramePreparation(false, null, 30), CancellationToken.None);
            var renderer = new SequenceRenderer(frames, new(), FullSky(), CancellationToken.None);
            var settings = new TimelapseSettings
            {
                Mode = TimelapseMode.Accumulative,
                Height = 0
            };
            var indices = settings.Select(5);
            var output = renderer.Render(indices, 1, settings);
            Assert(output.Data[(10 * 64 + 10) * 3] > .79 && output.Data[(10 * 64 + 34) * 3] < .02, "Accumulation leaked future frame.");
            settings.Mode = TimelapseMode.Moving;
            settings.Window = 2;
            settings.Comet = true;
            output = renderer.Render(indices, 4, settings);
            Assert(output.Data[(10 * 64 + 10) * 3] < .02 && output.Data[(10 * 64 + 34) * 3] > .79, "Moving trail expiry/head.");
            settings.Mode = TimelapseMode.Normal;
            settings.Comet = false;
            settings.Crop = new()
            {
                X = .25,
                Y = .25,
                Width = .5,
                Height = .5
            };
            output = renderer.Output(renderer.Render(indices, 0, settings), settings, false, true);
            Assert(output.Width == 32 && output.Height == 24, "Fixed crop.");
            settings.First = 2;
            settings.Last = 5;
            settings.Step = 2;
            settings.Reverse = true;
            Assert(settings.Select(5).SequenceEqual(new[] { 3, 1 }), "Range/step/reverse.");
        }
        finally
        {
            Directory.Delete(dir, true);
        }

        return Task.CompletedTask;
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2245", Justification = "Fixed-seed synthetic image noise is reproducible test data and has no security purpose.")]
    public static Task Alignment()
    {
        string dir = Path.Combine(Path.GetTempPath(), "alignment-studio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var first = new LinearImage(256, 192);
            var random = new Random(982);
            AddAlignmentTexture(first, random);
            var shifted = FrameAlignment.Translate(first.ToPixels(), new(-3, 2));
            var codec = new WpfImageCodec();
            string a = Path.Combine(dir, "a.png"), b = Path.Combine(dir, "b.png");
            codec.Encode(first.ToPixels(), a);
            codec.Encode(shifted, b);
            var pipeline = new FramePipeline(codec, [a, b], null, new FramePreparation(true, null, 30), CancellationToken.None);
            var restored = pipeline.Read(1);
            var reference = pipeline.Read(0);
            double error = 0;
            for (int y = 110; y < 180; y++)
            {
                for (int x = 10; x < 240; x++)
                {
                    error += Math.Abs(restored.Data[(y * 256 + x) * 3] - reference.Data[(y * 256 + x) * 3]);
                }
            }

            Assert(error < .01, $"Linear registration has wrong sign or samples ({error}).");
            Assert(pipeline.Common.Width < 1 && pipeline.Common.Height < 1, "Common crop not fixed.");
            var mask = new SkyMask { Feather = .02, Polygon = [new(.2, .2), new(.8, .2), new(.8, .5), new(.2, .5)], Strokes = [new([new(.5, .8)], .03, false)] };
            // Translate samples (x - 3, y + 2), so features move to (x + 3, y - 2).
            var shiftedMask = new SkyMask
            {
                Feather = mask.Feather,
                Polygon = mask.Polygon.Select(p => new ImagePoint(p.X + 3d / 256, p.Y - 2d / 192)).ToList(),
                Strokes = [new([new(.5 + 3d / 256, .8 - 2d / 192)], .03, false)]
            };
            var mapped = pipeline.MaskInReference(1, shiftedMask);
            var referenceMask = SkyMaskRasterizer.Rasterize(mask, 256, 192);
            Assert(SkyMaskRasterizer.Rasterize(mapped, 256, 192).Zip(referenceMask).All(p => Math.Abs(p.First - p.Second) < 1e-6), "Photo selection did not follow camera registration, including brush edits and feathering.");
            Assert(Numeric.NearlyEqual(shiftedMask.Polygon[0].X, .2 + 3d / 256), "Registration modified the saved photo selection.");
        }
        finally
        {
            Directory.Delete(dir, true);
        }

        return Task.CompletedTask;
    }

    public static Task MissingFrames()
    {
        string dir = Path.Combine(Path.GetTempPath(), "missing-studio-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var codec = new WpfImageCodec();
            var first = new LinearImage(180, 140);
            var last = new LinearImage(180, 140);
            var truth = new LinearImage(180, 140);
            void Paint(LinearImage image, double cx, double cy)
            {
                for (int y = Math.Max(0, (int)cy - 4); y < Math.Min(140, cy + 5); y++)
                {
                    for (int x = Math.Max(0, (int)cx - 4); x < Math.Min(180, cx + 5); x++)
                    {
                        double v = Math.Exp(-((x - cx) * (x - cx) + (y - cy) * (y - cy)) / 2);
                        int p = (y * 180 + x) * 3;
                        image.Data[p] = Math.Max(image.Data[p], (float)(.5 * v));
                        image.Data[p + 1] = Math.Max(image.Data[p + 1], (float)(.25 * v));
                        image.Data[p + 2] = Math.Max(image.Data[p + 2], (float)(.1 * v));
                    }
                }
            }

            for (int i = 0; i < 12; i++)
            {
                double x = 20 + i % 4 * 40, y = 20 + i / 4 * 40;
                Paint(first, x, y);
                Paint(last, x + 6, y + 2);
                for (int step = 0; step <= 12; step++)
                {
                    Paint(truth, x + step * .5, y + step / 6d);
                }
            }

            string a = Path.Combine(dir, "a.tiff"), b = Path.Combine(dir, "cloud.tiff"), c = Path.Combine(dir, "c.tiff");
            codec.EncodeLinear(first, a);
            codec.EncodeLinear(new LinearImage(180, 140), b);
            codec.EncodeLinear(last, c);
            var pipeline = new FramePipeline(codec, [a, b, c], null, new FramePreparation(false, null, 30), CancellationToken.None);
            var options = new AdvancedSettings
            {
                Gaps = GapMethod.Advanced,
                MaximumGapSeconds = 90
            };
            var renderer = new SequenceRenderer(pipeline, options, FullSky(), CancellationToken.None);
            var settings = new TimelapseSettings
            {
                Mode = TimelapseMode.Accumulative,
                Height = 0
            };
            var baseline = LinearStacker.Stack(2, i => i == 0 ? first : last, null, false);
            var result = renderer.Render([0, 1, 2], 2, settings);
            double mseBefore = baseline.Data.Zip(truth.Data, (x, y) => (x - y) * (x - y)).Average(), mseAfter = result.Data.Zip(truth.Data, (x, y) => (x - y) * (x - y)).Average();
            Assert(mseAfter < mseBefore * .5, $"Missing-frame reconstruction did not improve known truth: {mseBefore} -> {mseAfter}");
            int center = (21 * 180 + 23) * 3;
            double colorError = Math.Abs(result.Data[center + 1] / result.Data[center] - .5);
            Assert(colorError < .02, "Reconstructed chromatic ratio changed.");
            // Expected minor-axis sigma is one pixel, so three pixels away must remain weak.
            Assert(result.Data[(24 * 180 + 23) * 3] < result.Data[center] * .1, "Reconstructed trail inflated.");
            options.MaximumGapSeconds = 10;
            var shortRenderer = new SequenceRenderer(pipeline, options, FullSky(), CancellationToken.None);
            shortRenderer.Render([0, 1, 2], 2, settings);
            Assert(shortRenderer.Reconstructed!.All(v => v == 0), "Maximum temporal gap ignored.");
            Directory.CreateDirectory("artifacts");
            File.WriteAllText("artifacts/reconstruction-metrics.txt", $"Synthetic 12 Gaussian star trajectories; one absent frame; sigma=1 px\nMSE before: {mseBefore:G8}\nMSE after: {mseAfter:G8}\nGreen/red ratio error: {colorError:G8}\nWidth and maximum-gap rejection: passed\n");
        }
        finally
        {
            Directory.Delete(dir, true);
        }

        return Task.CompletedTask;
    }

    private static void CountChangedGround(LinearImage result, ref int groundChanged, LinearImage before)
    {
        for (int y = (int)(result.Height * .6); y < result.Height; y++)
        {
            for (int x = 0; x < result.Width; x++)
            {
                int p = (y * result.Width + x) * 3;
                if (!result.Data.AsSpan(p, 3).SequenceEqual(before.Data.AsSpan(p, 3)))
                {
                    groundChanged++;
                }
            }
        }
    }

    private static void AddAlignmentTexture(LinearImage first, Random random)
    {
        for (int y = 100; y < 192; y++)
        {
            for (int x = 0; x < 256; x++)
            {
                for (int c = 0; c < 3; c++)
                {
                    first.Data[(y * 256 + x) * 3 + c] = (float)(.1 + random.NextDouble() * .5);
                }
            }
        }
    }
}
