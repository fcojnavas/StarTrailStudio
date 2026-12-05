using System.IO;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.Tests;

internal static class ProcessingOptionsTests
{
    private static void Check(bool value, string message)
    {
        if (!value)
        {
            throw new InvalidOperationException(message);
        }
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2245", Justification = "Fixed-seed synthetic image noise is reproducible test data and has no security purpose.")]
    private static PixelBuffer Scene(int width = 256, int height = 160)
    {
        byte[] pixels = new byte[width * height * 4];
        var random = new Random(124);
        int cell = Math.Max(4, width / 64);
        byte[,] ground = new byte[height / cell + 1, width / cell + 1];
        for (int y = 0; y < ground.GetLength(0); y++)
        {
            for (int x = 0; x < ground.GetLength(1); x++)
            {
                ground[y, x] = (byte)random.Next(30, 180);
            }
        }

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int p = (y * width + x) * 4;
                byte value = y < height / 2 ? (byte)10 : ground[y / cell, x / cell];
                pixels[p] = pixels[p + 1] = pixels[p + 2] = value;
                pixels[p + 3] = 255;
            }
        }

        var frame = new PixelBuffer(width, height, pixels);
        Set(frame, 40, 25, 220, 220, 220);
        return frame;
    }

    private static void Set(PixelBuffer frame, int x, int y, byte b, byte g, byte r)
    {
        int p = (y * frame.Width + x) * 4;
        frame.Pixels[p] = b;
        frame.Pixels[p + 1] = g;
        frame.Pixels[p + 2] = r;
        frame.Pixels[p + 3] = 255;
    }

    public static Task Alignment()
    {
        foreach (int width in new[]
        {
            256,
            1024
        }

        )
        {
            var first = Scene(width, width * 5 / 8);
            var moved = FrameAlignment.Translate(first, new FrameShift(-3, 2));
            Set(moved, 43, 23, 10, 10, 10);
            Set(moved, 55, 23, 220, 220, 220); // Independent stellar motion.
            var registration = new FrameAlignment(first);
            Check(registration.TryEstimate(moved, out var shift) && shift == new FrameShift(3, -2), $"Camera translation was not recovered at width {width}: {shift}.");
            var aligned = FrameAlignment.Translate(moved, shift);
            Check(aligned.Pixels[(25 * width + 52) * 4] == 220, "Registration erased the star's independent motion.");
            var cropped = FrameAlignment.Crop(aligned, 0, 2, width - 3, first.Height);
            Check(cropped.Width == width - 3 && cropped.Height == first.Height - 2, "Common-area crop is wrong.");
        }

        var featureless = new PixelBuffer(128, 128, new byte[128 * 128 * 4]);
        Check(!new FrameAlignment(featureless).TryEstimate(featureless, out _), "Featureless sky was accepted as a foreground reference.");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        bool stopped = false;
        try
        {
            var alignment = new FrameAlignment(Scene(), cancel.Token);
            Check(!alignment.TryEstimate(featureless, out _), "Canceled alignment unexpectedly completed.");
        }
        catch (OperationCanceledException)
        {
            stopped = true;
        }

        Check(stopped, "Registration ignored cancellation.");
        return Task.CompletedTask;
    }

    public static Task Gaps()
    {
        var source = new PixelBuffer(32, 28, Enumerable.Range(0, 32 * 28).SelectMany(_ => new byte[] { 10, 10, 10, 255 }).ToArray());
        for (int x = 4; x <= 22; x++)
        {
            if (x < 12 || x > 14)
            {
                Set(source, x, 12, 200, 100, 60);
            }
        }

        Set(source, 5, 4, 200, 100, 60);
        Set(source, 8, 4, 200, 100, 60);
        byte[] original = (byte[])source.Pixels.Clone();
        var filled = TrailGapFiller.Fill(source, 3, .5);
        int p = (12 * 32 + 13) * 4;
        Check(filled.Pixels[p] == 105 && filled.Pixels[p + 1] == 55 && filled.Pixels[p + 2] == 35, "A small gap was not filled using the trail's color.");
        Check(filled.Pixels[(4 * 32 + 6) * 4] == 10, "Isolated stars were bridged.");
        Check(filled.Pixels[(20 * 32 + 13) * 4] == 10, "Background was modified.");
        Check(source.Pixels.SequenceEqual(original), "Gap filling changed its source buffer.");
        Check(TrailGapFiller.Fill(source, 1).Pixels[p] == 10, "A gap exceeding the configured radius was filled.");
        Check(ReferenceEquals(TrailGapFiller.Fill(source, 3, 0), source), "Zero strength changed the result.");
        var diagonal = new PixelBuffer(32, 28, Enumerable.Range(0, 32 * 28).SelectMany(_ => new byte[] { 10, 10, 10, 255 }).ToArray());
        for (int x = 4; x < 23; x++)
        {
            if (x != 11 && x != 12)
            {
                Set(diagonal, x, x, 200, 100, 60);
            }
        }

        Check(TrailGapFiller.Fill(diagonal, 4).Pixels[(11 * 32 + 11) * 4] > 10, "Diagonal gaps were not bridged.");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        bool stopped = false;
        try
        {
            TrailGapFiller.Fill(source, token: cancel.Token);
        }
        catch (OperationCanceledException)
        {
            stopped = true;
        }

        Check(stopped, "Gap filling ignored cancellation.");
        return Task.CompletedTask;
    }

    public static async Task Pipeline()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string a = Path.Combine(directory, "a.png"), b = Path.Combine(directory, "b.png");
            var first = Scene();
            var second = FrameAlignment.Translate(first, new FrameShift(-3, 2));
            codec.Encode(first, a);
            codec.Encode(second, b);
            var coordinator = new StackingCoordinator(codec);
            var plain = await coordinator.StackAsync([a, b], null, null, CancellationToken.None);
            var aligned = await coordinator.StackAsync([a, b], null, null, CancellationToken.None, options: new StackOptions { AlignFrames = true });
            Check(plain.Width == 256 && aligned.Width == 253 && aligned.Height == 158, "Alignment/cropping options were not applied.");
            var expected = FrameAlignment.Crop(first, 0, 2, 253, 160);
            Check(aligned.Pixels.SequenceEqual(expected.Pixels), "Aligned stack does not match its fixed foreground.");
            var sequence = new CumulativeOutput(codec, new CumulativeOptions(directory));
            var sequenceResult = await coordinator.StackAsync([a, b], null, null, CancellationToken.None, options: new StackOptions { AlignFrames = true }, cumulative: sequence);
            var initialStep = codec.Decode(Path.Combine(sequence.DirectoryPath, "000001.png"));
            Check(initialStep.Width == aligned.Width && initialStep.Height == aligned.Height && sequenceResult.Pixels.SequenceEqual(aligned.Pixels), "Cumulative alignment must keep a fixed common crop and the same final pixels.");
            string beforePath = Path.Combine(directory, "before.png"), afterPath = Path.Combine(directory, "after.png");
            codec.Encode(new PixelBuffer(256, 160, new byte[256 * 160 * 4]), beforePath);
            codec.Encode(new PixelBuffer(256, 160, new byte[256 * 160 * 4]), afterPath);
            string[] withReferences = [beforePath, a, b, afterPath];
            var referenceModels = withReferences.Select((p, i) => new StarTrailStudio.Core.Models.ImageFrame { FilePath = p, TrailsAnalyzed = true, TrailPreviousPath = i > 0 ? withReferences[i - 1] : null, TrailNextPath = i + 1 < withReferences.Length ? withReferences[i + 1] : null }).ToArray();
            var referenceOutput = new CumulativeOutput(codec, new CumulativeOptions(directory));
            var alignedInterior = await coordinator.StackAsync(withReferences, null, null, default, corrections: referenceModels, options: new StackOptions { AlignFrames = true, UseEndpointsAsReferences = true }, cumulative: referenceOutput);
            Check(alignedInterior.Pixels.SequenceEqual(aligned.Pixels), "Reference endpoints must not affect alignment or the common crop.");
            var comet = await coordinator.StackAsync([a, b], 2200, null, CancellationToken.None, options: new StackOptions { CometEnabled = true, AlignFrames = true, CropToCommonArea = false, FillGaps = true });
            Check(comet.Width == 256 && comet.Height == 160, "Disabling common crop must retain dimensions.");
            var gaps = new PixelBuffer(32, 20, Enumerable.Range(0, 640).SelectMany(_ => new byte[] { 10, 10, 10, 255 }).ToArray());
            for (int x = 3; x < 25; x++)
            {
                if (x != 12)
                {
                    Set(gaps, x, 10, 200, 100, 60);
                }
            }

            codec.Encode(gaps, a);
            var filled = await coordinator.StackAsync([a], null, null, CancellationToken.None, options: new StackOptions { FillGaps = true });
            Check(filled.Pixels[(10 * 32 + 12) * 4] > 10, "Pipeline did not apply gap filling.");
            var gapOutput = new CumulativeOutput(codec, new CumulativeOptions(directory));
            await coordinator.StackAsync([a], null, null, CancellationToken.None, options: new StackOptions { FillGaps = true }, cumulative: gapOutput);
            Check(codec.Decode(Path.Combine(gapOutput.DirectoryPath, "000001.png")).Pixels.SequenceEqual(filled.Pixels), "Cumulative images must include gap filling.");
            var preview = await coordinator.StackAsync([a], 2200, null, CancellationToken.None, options: new StackOptions { FillGaps = true });
            Check(preview.Pixels.SequenceEqual(filled.Pixels), "Preview and export do not use the same processing options.");
            bool refused = false;
            codec.Encode(new PixelBuffer(32, 20, new byte[32 * 20 * 4]), a);
            codec.Encode(new PixelBuffer(32, 20, new byte[32 * 20 * 4]), b);
            try
            {
                await coordinator.StackAsync([a, b], null, null, CancellationToken.None, options: new StackOptions { AlignFrames = true });
            }
            catch (InvalidOperationException)
            {
                refused = true;
            }

            Check(refused, "Pipeline silently accepted unreliable alignment.");
        }
        finally
        {
            Directory.Delete(directory, true);
        }
    }
}
