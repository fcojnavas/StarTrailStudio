using System.Diagnostics;
using System.IO;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Services;

public sealed record StackProgress(int Completed, int Total, string CurrentPath, PixelBuffer? Preview, bool PreparingAlignment = false, int NativePixelWidth = 0, StillStackProgressInfo? Details = null);
public enum TrailAnalysisState
{
    Current,
    Missing,
    SelectionChanged
}

public sealed class StackingCoordinator(IImageCodec codec)
{
    public static TrailAnalysisState GetAnalysisState(IReadOnlyList<string> paths, IReadOnlyList<ImageFrame> corrections)
    {
        if (corrections.Count != paths.Count)
        {
            return TrailAnalysisState.SelectionChanged;
        }

        if (corrections.Any(f => !f.TrailsAnalyzed))
        {
            return TrailAnalysisState.Missing;
        }

        for (int i = 0; i < paths.Count; i++)
        {
            ImageFrame f = corrections[i];
            if (!string.Equals(f.FilePath, paths[i], StringComparison.OrdinalIgnoreCase) || !string.Equals(f.TrailPreviousPath, i > 0 ? paths[i - 1] : null, StringComparison.OrdinalIgnoreCase) || !string.Equals(f.TrailNextPath, i + 1 < paths.Count ? paths[i + 1] : null, StringComparison.OrdinalIgnoreCase))
            {
                return TrailAnalysisState.SelectionChanged;
            }
        }

        return TrailAnalysisState.Current;
    }

    public Task<PixelBuffer> StackAsync(IReadOnlyList<string> paths, int? maxDimension, IProgress<StackProgress>? progress, CancellationToken cancellationToken, IReadOnlyList<ImageFrame>? corrections = null, StackOptions? options = null, CumulativeOutput? cumulative = null) => Task.Run(() => new StackExecution(codec, new StackInput(paths, maxDimension, corrections), options ?? new(), progress, cancellationToken, cumulative).Run(), cancellationToken);
    private sealed record StackInput(IReadOnlyList<string> Paths, int? Maximum, IReadOnlyList<ImageFrame>? Corrections);
    private sealed class StackExecution(IImageCodec codec, StackInput input, StackOptions options, IProgress<StackProgress>? progress, CancellationToken cancellationToken, CumulativeOutput? cumulative)
    {
        private IReadOnlyList<string> paths = input.Paths;
        private IReadOnlyList<ImageFrame>? corrections = input.Corrections;
        private readonly int? maxDimension = input.Maximum;
        private int start, end, stackCount, left, top, right, bottom;
        private PixelBuffer first = null!, current = null!;
        private PixelBuffer? previous;
        private LightenAccumulator accumulator = null!;
        private Stopwatch progressTimer = null!, previewTimer = null!;
        private FrameAlignment? alignment;
        private Dictionary<int, FrameShift> shifts = [];
        public PixelBuffer Run()
        {
            ValidateStackInput();
            if (options.ReverseOrder)
            {
                paths = paths.Reverse().ToArray();
                corrections = corrections?.Reverse().ToArray();
            }

            InitializeBuffers();
            PrepareCommonCrop();
            SeedCometHead(paths, corrections);
            PixelBuffer? completedResult = null;
            for (int index = start; index < end; index++)
            {
                AccumulateFrame(paths, corrections, ref completedResult, index);
            }

            PixelBuffer result = completedResult ?? Finish(accumulator.Snapshot());
            cancellationToken.ThrowIfCancellationRequested();
            if (progress is not null && maxDimension is not null && (alignment is not null || options.FillGaps))
            {
                progress.Report(new StackProgress(stackCount, stackCount, paths[end - 1], result, NativePixelWidth: result.Width));
            }

            return result;
        }

        private void Register(PixelBuffer frame, int index)
        {
            if (alignment is null)
            {
                return;
            }

            if (!shifts.TryGetValue(index, out FrameShift shift))
            {
                if (!alignment.TryEstimate(frame, out shift, cancellationToken))
                {
                    throw new InvalidOperationException($"{System.Windows.Application.Current?.TryFindResource("AlignmentFailed") as string ?? "No reliable foreground alignment was found. Disable alignment or use a sequence with a textured foreground."} ({Path.GetFileName(paths[index])})");
                }

                shifts[index] = shift;
            }

            left = Math.Max(left, -shift.X);
            top = Math.Max(top, -shift.Y);
            right = Math.Min(right, first.Width - shift.X);
            bottom = Math.Min(bottom, first.Height - shift.Y);
        }

        private PixelBuffer Align(PixelBuffer frame, int index) => alignment is null ? frame : FrameAlignment.Translate(frame, shifts[index], cancellationToken);
        private PixelBuffer Finish(PixelBuffer image)
        {
            if (alignment is not null && options.CropToCommonArea)
            {
                image = FrameAlignment.Crop(image, left, top, right, bottom, cancellationToken);
            }

            if (options.FillGaps)
            {
                int radius = Math.Clamp((int)Math.Round(Math.Max(first.Width, first.Height) * 6d / 2200), 1, 24);
                image = TrailGapFiller.Fill(image, radius, token: cancellationToken);
            }

            return image;
        }

        private void SaveStepAndReportProgress(IReadOnlyList<string> paths, int index, ref PixelBuffer? completedResult)
        {
            SaveCumulativeStep(index, ref completedResult);
            PixelBuffer? preview = progress is not null && (index == start || index == end - 1 || previewTimer.ElapsedMilliseconds >= 500) ? accumulator.Preview() : null;
            if (preview is not null)
            {
                previewTimer.Restart();
            }

            bool shouldReport = preview is not null || progressTimer.ElapsedMilliseconds >= 100;
            if (shouldReport)
            {
                progress?.Report(new StackProgress(index - start + 1, stackCount, paths[index], preview, NativePixelWidth: accumulator.Width));
                progressTimer.Restart();
            }
        }

        private void AccumulateFrame(IReadOnlyList<string> paths, IReadOnlyList<ImageFrame>? corrections, ref PixelBuffer? completedResult, int index)
        {
            cancellationToken.ThrowIfCancellationRequested();
            PixelBuffer? next = corrections is not null && index + 1 < paths.Count ? codec.Decode(paths[index + 1], maxDimension) : null;
            PixelBuffer frame = current;
            if (corrections is null)
            {
                frame = index == start ? first : codec.Decode(paths[index], maxDimension);
            }

            Register(frame, index);
            CorrectFrame(corrections, index, next, ref frame);
            accumulator.Add(Align(frame, index), options.CometEnabled ? CometFade.Weight(index - start, stackCount, options.CometLength, options.CometBothEnds) : 1);
            previous = current;
            if (next is not null)
            {
                current = next;
            }

            SaveStepAndReportProgress(paths, index, ref completedResult);
        }

        private void SeedCometHead(IReadOnlyList<string> paths, IReadOnlyList<ImageFrame>? corrections)
        {
            if (options.CometEnabled && cumulative is null)
            {
                // Lighten is order-independent. Seed with a frame whose weight is
                // one so progress previews never start black or ramp up exposure.
                // Correct this frame too: otherwise its unwanted trails would be
                // permanently retained by the maximum accumulator.
                int anchorIndex = start + (options.CometBothEnds ? stackCount / 2 : stackCount - 1);
                cancellationToken.ThrowIfCancellationRequested();
                PixelBuffer anchor = anchorIndex == start ? first : codec.Decode(paths[anchorIndex], maxDimension);
                Register(anchor, anchorIndex);
                anchor = CorrectCometAnchor(paths, corrections, anchorIndex, anchor);

                accumulator.Add(Align(anchor, anchorIndex));
                if (progress is not null)
                {
                    progress.Report(new StackProgress(0, stackCount, paths[anchorIndex], accumulator.Preview(), NativePixelWidth: accumulator.Width));
                }
            }
        }

        private PixelBuffer CorrectCometAnchor(IReadOnlyList<string> paths, IReadOnlyList<ImageFrame>? corrections, int index, PixelBuffer anchor)
        {
            if (corrections is null || !corrections[index].Trails.Any(t => t.IsEnabled)) { return anchor; }
            if (index > 0 && index + 1 < paths.Count)
            {
                PixelBuffer before = codec.Decode(paths[index - 1], maxDimension);
                PixelBuffer after = codec.Decode(paths[index + 1], maxDimension);
                return TemporalTrailCleaner.Correct(before, anchor, after, corrections[index].Trails, cancellationToken);
            }
            int adjacentIndex = index == 0 ? 1 : index - 1;
            var adjacent = paths.Count > 1 ? codec.Decode(paths[adjacentIndex], maxDimension) : anchor;
            return TemporalTrailCleaner.CorrectStars(anchor, corrections[index].Trails, cancellationToken, adjacent);
        }

        private void ValidateStackInput()
        {
            if (paths.Count == 0)
            {
                throw new InvalidOperationException("No included frames are available.");
            }

            if (options.UseEndpointsAsReferences && (corrections is null || paths.Count < 3))
            {
                throw new InvalidOperationException("Reference-only endpoints require trail correction and at least three included photos.");
            }

            if (corrections is not null)
            {
                TrailAnalysisState state = GetAnalysisState(paths, corrections);
                if (state != TrailAnalysisState.Current)
                {
                    throw new InvalidOperationException(state == TrailAnalysisState.Missing ? "Complete trail detection before applying correction." : "Repeat trail detection after changing the frame selection.");
                }
            }
        }

        private void InitializeBuffers()
        {
            cancellationToken.ThrowIfCancellationRequested();
            start = options.UseEndpointsAsReferences ? 1 : 0;
            end = paths.Count - (options.UseEndpointsAsReferences ? 1 : 0);
            stackCount = end - start;
            first = codec.Decode(paths[start], maxDimension);
            accumulator = new LightenAccumulator(first.Width, first.Height);
            progressTimer = Stopwatch.StartNew();
            previewTimer = Stopwatch.StartNew();
            previous = options.UseEndpointsAsReferences ? codec.Decode(paths[0], maxDimension) : null;
            current = first;
            alignment = options.AlignFrames && stackCount > 1 ? new FrameAlignment(first, cancellationToken) : null;
            shifts = new Dictionary<int, FrameShift>
            {
                [start] = default
            };
            left = 0;
            top = 0;
            right = first.Width;
            bottom = first.Height;
        }

        private void PrepareCommonCrop()
        {
            // Establish one common crop for the whole exported sequence.
            if (cumulative is not null && alignment is not null && options.CropToCommonArea)
            {
                for (int i = start + 1; i < end; i++)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    Register(codec.Decode(paths[i], maxDimension), i);
                    progress?.Report(new StackProgress(i - start + 1, stackCount, paths[i], null, PreparingAlignment: true));
                }
            }
        }

        private void SaveCumulativeStep(int index, ref PixelBuffer? completedResult)
        {
            if (cumulative?.ShouldSave(index - start + 1, stackCount) == true)
            {
                PixelBuffer step = Finish(accumulator.Snapshot());
                cumulative.Save(step, index - start + 1, cancellationToken);
                if (index == end - 1)
                {
                    completedResult = step;
                }
            }
        }

        private void CorrectFrame(IReadOnlyList<ImageFrame>? corrections, int index, PixelBuffer? next, ref PixelBuffer frame)
        {
            if (corrections is not null && previous is not null && next is not null && corrections[index].Trails.Any(t => t.IsEnabled))
            {
                frame = TemporalTrailCleaner.Correct(previous, current, next, corrections[index].Trails, cancellationToken);
            }
            else if (corrections is not null)
            {
                frame = TemporalTrailCleaner.CorrectStars(frame, corrections[index].Trails, cancellationToken, previous ?? next);
            }
        }
    }
}
