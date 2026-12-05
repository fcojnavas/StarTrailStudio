using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public readonly record struct LinearStackingOptions(bool Improved, GroundStackingMethod? GroundMethod = null, GroundStackingMethod SkyMethod = GroundStackingMethod.Lighten, LinearImage? Reference = null, Action<LinearStackingStage>? StageProgress = null, LinearStackingReuse? Reuse = null);

public static class LinearStacker
{
    public static int StageCount(LinearStackingOptions options)
    {
        var ground = options.GroundMethod ?? (options.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);
        if (options.SkyMethod == GroundStackingMethod.Lighten && ground != GroundStackingMethod.SingleFrame)
        {
            return options.Improved || ground == GroundStackingMethod.RejectionMean ? 3 : 1;
        }
        int skyPasses = LinearStackingStages.Passes(options.SkyMethod, options.Improved);
        bool shared = options.SkyMethod == ground && !(options.Improved && options.SkyMethod == GroundStackingMethod.Lighten);
        return shared ? skyPasses : skyPasses + LinearStackingStages.Passes(ground, false);
    }
    // Parallel batches divide pixels, never input frames. Each batch finishes before
    // the next read, preserving temporal arithmetic order and bounded image storage.
    public static LinearImage Stack(int count, Func<int, LinearImage> read, float[]? mask, bool improved, Func<int, double>? weight = null, CancellationToken token = default, Action<int, LinearImage>? progress = null)
        => Stack(count, read, mask, new LinearStackingOptions(improved), weight, token, progress);

    public static LinearImage Stack(int count, Func<int, LinearImage> read, float[]? mask, LinearStackingOptions options, Func<int, double>? weight = null, CancellationToken token = default, Action<int, LinearImage>? progress = null)
    {
        var groundMode = options.GroundMethod ?? (options.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);
        if (options.SkyMethod != GroundStackingMethod.Lighten || groundMode == GroundStackingMethod.SingleFrame)
        {
            return RegionalLinearStacker.Stack(count, read, mask, options, weight, token, progress);
        }
        Validate(count, mask, options.Improved, groundMode);
        token.ThrowIfCancellationRequested();
        var reused = TryReuse(count, read, mask, options, (weight, token, progress));
        if (reused is not null) { return reused; }
        ReportFirstStage(options, groundMode);
        var first = read(0);
        var result = new LinearImage(first.Width, first.Height);
        if (!options.Improved && groundMode == GroundStackingMethod.Lighten)
        {
            StackSimpleMaximum(count, read, mask, (weight, token, options.Reuse), (first, result), progress);
            return result;
        }
        if (!options.Improved && groundMode == GroundStackingMethod.Darken)
        {
            AccumulateDarkened(count, read, mask!, (weight, token, options.Reuse), (first, result), progress);
            return result;
        }
        return StackStatistical(count, read, mask!, (options.Improved, groundMode, options.StageProgress, options.Reuse), (first, result), (weight, token), progress);
    }

    private static LinearImage? TryReuse(int count, Func<int, LinearImage> read, float[]? mask, LinearStackingOptions options, (Func<int, double>? Weight, CancellationToken Token, Action<int, LinearImage>? Progress) operation)
    {
        if (options.Reuse is not { } reuse) { return null; }
        var sky = reuse.Read(LinearStackingZone.Sky);
        var ground = reuse.Read(LinearStackingZone.Ground);
        return sky is null && ground is null ? null : RegionalLinearStacker.StackCached(count, read, mask, options, operation, (sky, ground));
    }

    private static void StackSimpleMaximum(int count, Func<int, LinearImage> read, float[]? mask, (Func<int, double>? Weight, CancellationToken Token, LinearStackingReuse? Reuse) operation, (LinearImage First, LinearImage Result) buffers, Action<int, LinearImage>? progress)
    {
        var ground = operation.Reuse is not null && operation.Weight is not null ? new LinearImage(buffers.First.Width, buffers.First.Height) : null;
        AccumulateMaximum(count, read, mask, (operation.Weight, operation.Token), buffers, progress, ground);
        StoreRegions(operation.Reuse, buffers.Result, ground ?? buffers.Result, operation.Token);
    }

    private static void StoreRegions(LinearStackingReuse? reuse, LinearImage sky, LinearImage ground, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        reuse?.Store(LinearStackingZone.Sky, sky);
        reuse?.Store(LinearStackingZone.Ground, ground);
    }

    private static void ReportFirstStage(LinearStackingOptions options, GroundStackingMethod groundMode)
    {
        bool statistical = options.Improved || groundMode == GroundStackingMethod.RejectionMean;
        LinearStackingStages.Report(options.StageProgress, statistical ? LinearStackingPhase.Measuring : LinearStackingPhase.Accumulating, 1, statistical ? 3 : 1);
    }

    private static void Validate(int count, float[]? mask, bool improved, GroundStackingMethod groundMode)
    {
        if (count < 1) { throw new ArgumentException("No frames."); }
        if (!Enum.IsDefined(groundMode)) { throw new ArgumentOutOfRangeException(nameof(groundMode)); }
        if ((improved || groundMode != GroundStackingMethod.Lighten) && mask is null)
        {
            throw new InvalidOperationException("Define the sky mask first / Define primero la máscara de cielo.");
        }
    }

    private static LinearImage StackStatistical(int count, Func<int, LinearImage> read, float[] mask, (bool Improved, GroundStackingMethod GroundMode, Action<LinearStackingStage>? StageProgress, LinearStackingReuse? Reuse) options, (LinearImage First, LinearImage Result) buffers, (Func<int, double>? Weight, CancellationToken Token) operation, Action<int, LinearImage>? progress)
    {
        var (first, result) = buffers;
        var (weight, token) = operation;
        var (improved, groundMode, stageProgress, reuse) = options;
        int length = result.Data.Length;
        // Two-pass sigma-clipped mean, memory O(image size), independent of frame count.
        var mean = new float[length / 3];
        var variance = new float[length / 3];
        var ground = improved && groundMode != GroundStackingMethod.RejectionMean ? new LinearImage(first.Width, first.Height) : null;
        MeasureStatistics(count, read, token, (first, result, ground, groundMode), (mean, variance));
        var background = new LinearImage(result.Width, result.Height);
        var accepted = new int[length / 3];
        LinearStackingStages.Report(stageProgress, LinearStackingPhase.Rejecting, 2, 3);
        AccumulateBackground(count, read, token, mean, variance, background, accepted);
        // A mean has at least one point within 1.5 sample deviations; numerical fallback is neutral luminance.
        NormalizeBackground(background, mean, accepted, token);

        ground ??= background;
        token.ThrowIfCancellationRequested();
        reuse?.Store(LinearStackingZone.Ground, ground);
        LinearStackingStages.Report(stageProgress, LinearStackingPhase.Accumulating, 3, 3);
        if (!improved)
        {
            return StackMaximumWithGround(count, read, mask, (first, result, ground), (weight, token, reuse), progress);
        }

        var best = new float[accepted.Length];
        var preview = progress is null ? null : new LinearImage(result.Width, result.Height);
        SelectStellarSignal(count, read, weight, token, (result, background), best,
            progress is null ? null : completed => ReportStellarProgress(completed, (result, background, ground), mask, preview!, progress));
        if (reuse is not null)
        {
            var sky = background.Copy();
            for (int i = 0; i < sky.Data.Length; i++) { sky.Data[i] += result.Data[i]; }
            token.ThrowIfCancellationRequested();
            reuse.Store(LinearStackingZone.Sky, sky);
        }
        BlendStellarSignal((result, background, ground), mask, result, token);

        return result;
    }

    private static LinearImage StackMaximumWithGround(int count, Func<int, LinearImage> read, float[] mask, (LinearImage First, LinearImage Result, LinearImage Ground) buffers, (Func<int, double>? Weight, CancellationToken Token, LinearStackingReuse? Reuse) operation, Action<int, LinearImage>? progress)
    {
        var (first, result, ground) = buffers;
        var (weight, token, reuse) = operation;
        var partial = progress is null ? null : new LinearImage(result.Width, result.Height);
        AccumulateMaximum(count, read, mask, (weight, token), (first, result),
            progress is null ? null : (completed, _) =>
            {
                BlendGround(result, ground, mask, partial!);
                progress(completed, partial!);
            });
        token.ThrowIfCancellationRequested();
        reuse?.Store(LinearStackingZone.Sky, result);
        BlendGround(result, ground, mask, result);
        return result;
    }

    private static void BlendGround(LinearImage sky, LinearImage ground, float[] mask, LinearImage output)
    {
        ImageParallel.ForRows(output.Width, output.Height, (start, end) =>
        {
            for (int p = start * output.Width; p < end * output.Width; p++)
            {
                float m = mask[p];
                for (int c = 0; c < 3; c++)
                {
                    int i = p * 3 + c;
                    output.Data[i] = sky.Data[i] * m + ground.Data[i] * (1 - m);
                }
            }
        });
    }

    private static void AccumulateGroundPixel(LinearImage image, LinearImage ground, int p, bool first, GroundStackingMethod mode)
    {
        int k = p * 3;
        if (mode == GroundStackingMethod.Lighten)
        {
            for (int c = 0; c < 3; c++) { ground.Data[k + c] = Math.Max(ground.Data[k + c], image.Data[k + c]); }
        }
        else if (first || image.Luminance(p) < ground.Luminance(p))
        {
            // Select one RGB observation by luminance; independent channel minima alter color.
            for (int c = 0; c < 3; c++) { ground.Data[k + c] = image.Data[k + c]; }
        }
    }

    private static void AccumulateDarkened(int count, Func<int, LinearImage> read, float[] mask, (Func<int, double>? Weight, CancellationToken Token, LinearStackingReuse? Reuse) operation, (LinearImage First, LinearImage Result) buffers, Action<int, LinearImage>? progress)
    {
        var (first, result) = buffers;
        var (weight, token, reuse) = operation;
        var ground = new LinearImage(result.Width, result.Height);
        var preview = progress is null ? null : new LinearImage(result.Width, result.Height);
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = f == 0 ? first : read(f);
            Check(image, result);
            if (f == 0) { first = null!; }
            float w = (float)(weight?.Invoke(f) ?? 1);
            ImageParallel.ForRows(result.Width, result.Height, (rowStart, rowEnd) =>
            {
                for (int p = rowStart * result.Width; p < rowEnd * result.Width; p++)
                {
                    AccumulateGroundPixel(image, ground, p, f == 0, GroundStackingMethod.Darken);
                    for (int c = 0; c < 3; c++)
                    {
                        int k = p * 3 + c;
                        result.Data[k] = Math.Max(result.Data[k], image.Data[k] * (1 - mask[p] + mask[p] * w));
                    }
                }
            }, token);
            if (progress is not null)
            {
                BlendGround(result, ground, mask, preview!);
                progress(f + 1, preview!);
            }
        }
        StoreRegions(reuse, result, ground, token);
        BlendGround(result, ground, mask, result);
    }

    private static void Check(LinearImage a, LinearImage b)
    {
        if (a.Width != b.Width || a.Height != b.Height)
        {
            throw new ArgumentException("Frame dimensions differ.");
        }
    }

    private static void SelectStellarSignal(int count, Func<int, LinearImage> read, Func<int, double>? weight, CancellationToken token, (LinearImage Result, LinearImage Background) buffers, float[] best, Action<int>? progress)
    {
        var (result, background) = buffers;
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = read(f);
            float w = (float)(weight?.Invoke(f) ?? 1);
            ImageParallel.ForRows(result.Width, result.Height, (rowStart, rowEnd) =>
            {
                for (int p = rowStart * result.Width; p < rowEnd * result.Width; p++)
                {
                    int k = p * 3;
                    // Keep signed RGB residuals from the same observation. Clamping
                    // channels separately changes color when a channel is below the mean.
                    float r = image.Data[k] - background.Data[k], g = image.Data[k + 1] - background.Data[k + 1], b = image.Data[k + 2] - background.Data[k + 2];
                    float l = (.2126f * r + .7152f * g + .0722f * b) * w;
                    if (l <= best[p])
                    {
                        continue;
                    }

                    best[p] = l;
                    result.Data[k] = r * w;
                    result.Data[k + 1] = g * w;
                    result.Data[k + 2] = b * w;
                }
            }, token);
            progress?.Invoke(f + 1);
        }
    }

    private static void ReportStellarProgress(int completed, (LinearImage Result, LinearImage Background, LinearImage Ground) buffers, float[] mask, LinearImage preview, Action<int, LinearImage> progress)
    {
        BlendStellarSignal(buffers, mask, preview, CancellationToken.None);
        progress(completed, preview);
    }

    private static void BlendStellarSignal((LinearImage Result, LinearImage Background, LinearImage Ground) buffers, float[] mask, LinearImage output, CancellationToken token)
    {
        var (result, background, ground) = buffers;
        ImageParallel.ForRows(output.Width, output.Height, (start, end) =>
        {
            for (int p = start * output.Width; p < end * output.Width; p++)
            {
                float m = mask[p];
                for (int c = 0; c < 3; c++)
                {
                    int i = p * 3 + c;
                    output.Data[i] = background.Data[i] + result.Data[i] * m + (ground.Data[i] - background.Data[i]) * (1 - m);
                }
            }
        }, token);
    }

    private static void NormalizeBackground(LinearImage background, float[] mean, int[] accepted, CancellationToken token)
    {
        ImageParallel.ForRows(background.Width, background.Height, (start, end) =>
        {
            for (int p = start * background.Width; p < end * background.Width; p++)
            {
                int count = accepted[p];
                for (int c = 0; c < 3; c++)
                {
                    int i = p * 3 + c;
                    background.Data[i] = count > 0 ? background.Data[i] / count : mean[p];
                }
            }
        }, token);
    }

    private static void PrepareRejectionLimits(int count, float[] limits, int width, int height, CancellationToken token)
    {
        int divisor = Math.Max(1, count - 1);
        ImageParallel.ForRows(width, height, (rowStart, rowEnd) =>
        {
            for (int p = rowStart * width; p < rowEnd * width; p++)
            {
                double threshold = Math.Max(.0001, 1.5 * Math.Sqrt(limits[p] / divisor));
                float limit = (float)threshold;
                // The compared residual is float32. Round the cached double threshold
                // downward to preserve its exact acceptance boundary, reusing variance storage.
                limits[p] = limit > threshold ? MathF.BitDecrement(limit) : limit;
            }
        }, token);
    }

    private static void AccumulateBackground(int count, Func<int, LinearImage> read, CancellationToken token, float[] mean, float[] limits, LinearImage background, int[] accepted)
    {
        PrepareRejectionLimits(count, limits, background.Width, background.Height, token);
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = read(f);
            ImageParallel.ForRows(background.Width, background.Height, (rowStart, rowEnd) =>
            {
                for (int p = rowStart * background.Width; p < rowEnd * background.Width; p++)
                {
                    int k = p * 3;
                    bool valid = Math.Abs(image.Luminance(p) - mean[p]) <= limits[p];
                    if (!valid)
                    {
                        continue;
                    }

                    accepted[p]++;
                    for (int c = 0; c < 3; c++)
                    {
                        background.Data[k + c] += image.Data[k + c];
                    }
                }
            }, token);
        }
    }

    private static void MeasureStatistics(int count, Func<int, LinearImage> read, CancellationToken token, (LinearImage First, LinearImage Result, LinearImage? Ground, GroundStackingMethod GroundMode) buffers, (float[] Mean, float[] Variance) statistics)
    {
        var (first, result, ground, groundMode) = buffers;
        var (mean, variance) = statistics;
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = f == 0 ? first : read(f);
            Check(image, result);
            if (f == 0)
            {
                first = null!;
            }

            ImageParallel.ForRows(result.Width, result.Height, (rowStart, rowEnd) =>
            {
                for (int i = rowStart * result.Width; i < rowEnd * result.Width; i++)
                {
                    float l = image.Luminance(i), d = l - mean[i];
                    mean[i] += d / (f + 1);
                    variance[i] += d * (l - mean[i]);
                    if (ground is not null) { AccumulateGroundPixel(image, ground, i, f == 0, groundMode); }
                }
            }, token);
        }
    }

    private static void AccumulateMaximum(int count, Func<int, LinearImage> read, float[]? mask, (Func<int, double>? Weight, CancellationToken Token) operation, (LinearImage First, LinearImage Result) buffers, Action<int, LinearImage>? progress, LinearImage? unweighted = null)
    {
        var (first, result) = buffers;
        var (weight, token) = operation;
        for (int f = 0; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = f == 0 ? first : read(f);
            Check(image, result);
            first = null!;
            float w = (float)(weight?.Invoke(f) ?? 1);
            ImageParallel.ForRows(result.Width, result.Height, (rowStart, rowEnd) =>
            {
                for (int i = rowStart * result.Width * 3; i < rowEnd * result.Width * 3; i++)
                {
                    float m = mask?[i / 3] ?? 1;
                    result.Data[i] = Math.Max(result.Data[i], image.Data[i] * (1 - m + m * w));
                    if (unweighted is not null) { unweighted.Data[i] = Math.Max(unweighted.Data[i], image.Data[i]); }
                }
            }, token);
            progress?.Invoke(f + 1, result);
        }
    }
}






