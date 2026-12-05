using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;

public enum TrailAnalysisPhase
{
    Reading,
    Detecting,
    RecoveringGaps,
    CheckingContinuity,
    Completed
}

public sealed record TrailAnalysisProgress(int Completed, int Total, string CurrentPath, TrailAnalysisPhase Phase, int Candidates, IReadOnlyList<TrailCandidate>? FrameTrails = null);
public sealed class TrailAnalysisService(IImageCodec codec)
{
    public Task<List<List<TrailCandidate>>> AnalyzeAsync(IReadOnlyList<string> paths, IProgress<TrailAnalysisProgress>? progress, CancellationToken token, bool includeStars = false) => Task.Run(() =>
    {
        if (paths.Count < 3)
        {
            throw new InvalidOperationException("At least three consecutive frames are required.");
        }

        var result = new List<List<TrailCandidate>>
        {
            new()
        };
        int candidates = 0;
        var geometry = new CaptureGeometry?[paths.Count];
        var starRadii = new int[paths.Count];
        var stars = new List<List<TrailCandidate>> { new() };
        PixelBuffer Read(int index, int completed)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report(new(completed, paths.Count, paths[index], TrailAnalysisPhase.Reading, candidates));
            token.ThrowIfCancellationRequested();
            geometry[index] = CaptureGeometry.Read(paths[index]);
            PixelBuffer image = codec.Decode(paths[index], TemporalTrailCleaner.AnalysisDimension);
            token.ThrowIfCancellationRequested();
            return image;
        }

        PixelBuffer previous = Read(0, 0);
        PixelBuffer current = Read(1, 0);
        for (int i = 1; i < paths.Count - 1; i++)
        {
            token.ThrowIfCancellationRequested();
            PixelBuffer next = Read(i + 1, i - 1);
            progress?.Report(new(i - 1, paths.Count, paths[i], TrailAnalysisPhase.Detecting, candidates));
            int starRadius = geometry[i]?.StarDisplacementRadius(current.Width, current.Height, geometry[i - 1], geometry[i + 1]) ?? 1;
            starRadii[i] = starRadius;
            result.Add(TemporalTrailCleaner.Detect(previous, current, next, token, stellarMotionRadius: starRadius, includeShortCandidates: true));
            int removalRadius = StarRemovalRadius(current, geometry[i], geometry[i - 1], geometry[i + 1]);
            DetectOptionalStars(stars, includeStars, previous, current, next, removalRadius, token);
            candidates += result[^1].Count(t => !t.RequiresSequenceSupport);
            progress?.Report(new(i, paths.Count, paths[i], TrailAnalysisPhase.Detecting, candidates, result[^1].Where(t => !t.RequiresSequenceSupport).Select(t => t.Snapshot()).ToArray()));
            previous = current;
            current = next;
        }

        result.Add(new()); // Transient endpoint trails have no two-sided reference.
        stars.Add(DetectEndpointStars(includeStars, previous, current, StarRemovalRadius(current, geometry[^1], geometry[^2], null), token));
        // Tiny lines need a coherent moving track across at least four frames. Never
        // expose isolated short residuals as selectable corrections, even in select-all mode.
        var supported = new HashSet<TrailCandidate>();
        SupportSequenceTracks(i => progress?.Report(new(paths.Count - 2, paths.Count, paths[i], TrailAnalysisPhase.CheckingContinuity, candidates)), token, result, starRadii, current, supported);
        RetainSupportedFragments(token, result, current, supported);
        candidates = result.Sum(f => f.Count);
        RecoverSupportedGaps(paths, progress, token, result, ref candidates, geometry, current);
        ClassifySequence(paths, progress, token, result, candidates, current, supported);
        AppendStars(paths, progress, result, stars, includeStars, token);
        candidates = result.Sum(f => f.Count);
        token.ThrowIfCancellationRequested();
        progress?.Report(new(paths.Count, paths.Count, paths[^1], TrailAnalysisPhase.Completed, candidates));
        return result;
    }, token);

    private static int StarRemovalRadius(PixelBuffer image, CaptureGeometry? geometry, CaptureGeometry? previous, CaptureGeometry? next)
        => geometry?.StarDisplacementRadius(image.Width, image.Height, previous, next, protectShortExposures: false) ?? 1;

    private static void DetectOptionalStars(List<List<TrailCandidate>> stars, bool enabled, PixelBuffer previous, PixelBuffer current, PixelBuffer next, int radius, CancellationToken token)
    {
        if (!enabled) { stars.Add(new()); return; }
        if (stars.Count == 1) { stars[0] = DetectEndpointStars(true, current, previous, radius, token); }
        stars.Add(TemporalTrailCleaner.DetectStars(previous, current, next, radius, token));
    }

    private static List<TrailCandidate> DetectEndpointStars(bool enabled, PixelBuffer adjacent, PixelBuffer endpoint, int radius, CancellationToken token)
        => enabled ? TemporalTrailCleaner.DetectStars(adjacent, endpoint, adjacent, radius, token) : new();

    private static void AppendStars(IReadOnlyList<string> paths, IProgress<TrailAnalysisProgress>? progress, List<List<TrailCandidate>> result, List<List<TrailCandidate>> stars, bool enabled, CancellationToken token)
    {
        if (!enabled) { return; }
        int count = result.Sum(f => f.Count) + stars.Sum(f => f.Count);
        for (int i = 0; i < paths.Count; i++)
        {
            token.ThrowIfCancellationRequested();
            result[i].AddRange(stars[i]);
            progress?.Report(new(paths.Count - 2, paths.Count, paths[i], TrailAnalysisPhase.CheckingContinuity, count, result[i].Where(t => t.Kind != TrailKind.Star).Select(t => t.Snapshot()).ToArray()));
        }
    }
    private static bool IsOccludedExtension(TrailCandidate anchor, TrailCandidate fragment, int w, int h)
    {
        double x = (anchor.X2 - anchor.X1) * w, y = (anchor.Y2 - anchor.Y1) * h;
        double length = Math.Sqrt(x * x + y * y);
        if (length < 80)
        {
            return false;
        }

        double dx = ((fragment.X1 + fragment.X2) / 2 - anchor.X1) * w;
        double dy = ((fragment.Y1 + fragment.Y2) / 2 - anchor.Y1) * h;
        double along = (dx * x + dy * y) / length;
        double gap = Math.Max(-along, along - length);
        double across = Math.Abs(dx * y - dy * x) / length;
        // Only extend a confirmed aircraft trajectory to a nearby red transient.
        // Keep its independent narrow mask: the intervening foreground is untouched.
        return gap > 0 && gap <= Math.Min(60, length * .4) && across <= Math.Max(2, anchor.Radius * Math.Max(w, h));
    }

    private static bool Covers(TrailCandidate line, TrailCandidate segment, int w, int h)
    {
        double x = (line.X2 - line.X1) * w, y = (line.Y2 - line.Y1) * h;
        double length = Math.Sqrt(x * x + y * y);
        if (length == 0)
        {
            return false;
        }

        double dx = ((segment.X1 + segment.X2) / 2 - line.X1) * w;
        double dy = ((segment.Y1 + segment.Y2) / 2 - line.Y1) * h;
        double along = (dx * x + dy * y) / length;
        return along >= 0 && along <= length && Math.Abs(dx * y - dy * x) / length <= line.Radius * Math.Max(w, h);
    }

    private static bool ShortLink(TrailCandidate a, TrailCandidate b, int w, int h, int starRadius)
    {
        double ax = (a.X2 - a.X1) * w, ay = (a.Y2 - a.Y1) * h;
        double bx = (b.X2 - b.X1) * w, by = (b.Y2 - b.Y1) * h;
        double al = Math.Sqrt(ax * ax + ay * ay), bl = Math.Sqrt(bx * bx + by * by);
        if (al == 0 || bl == 0)
        {
            return false;
        }

        double dx = (b.X1 + b.X2 - a.X1 - a.X2) * w / 2, dy = (b.Y1 + b.Y2 - a.Y1 - a.Y2) * h / 2;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        return distance > Math.Max(2.5, starRadius * 2) && distance < Math.Max(al, bl) * 2.5;
    }

    private static bool AlignedTrack(TrailCandidate a, TrailCandidate b, TrailCandidate c, TrailCandidate d, int w, int h)
    {
        double dx = (d.X1 + d.X2 - a.X1 - a.X2) * w, dy = (d.Y1 + d.Y2 - a.Y1 - a.Y2) * h;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        if (distance == 0)
        {
            return false;
        }

        // Centroids are more reliable than fitted angles for 3–6 pixel segments,
        // especially at star crossings. Require directional evidence in half the track.
        return new[]
        {
            a,
            b,
            c,
            d
        }.Count(t =>
        {
            double x = (t.X2 - t.X1) * w, y = (t.Y2 - t.Y1) * h;
            double length = Math.Sqrt(x * x + y * y);
            return length > 0 && Math.Abs(x * dx + y * dy) / (length * distance) >= .8;
        }) >= 2;
    }

    private static bool Steady(TrailCandidate first, TrailCandidate middle, TrailCandidate last, int w, int h)
    {
        double dx = (middle.X1 + middle.X2 - first.X1 - first.X2) * w / 2, dy = (middle.Y1 + middle.Y2 - first.Y1 - first.Y2) * h / 2;
        double ex = (last.X1 + last.X2 - middle.X1 - middle.X2) * w / 2, ey = (last.Y1 + last.Y2 - middle.Y1 - middle.Y2) * h / 2;
        return Math.Sqrt(Math.Pow(ex - dx, 2) + Math.Pow(ey - dy, 2)) <= Math.Max(1.5, Math.Sqrt(dx * dx + dy * dy) * .35);
    }

    private static bool Continues(TrailCandidate a, TrailCandidate b, int width, int height)
    {
        double ax = (a.X2 - a.X1) * width, ay = (a.Y2 - a.Y1) * height;
        double bx = (b.X2 - b.X1) * width, by = (b.Y2 - b.Y1) * height;
        double al = Math.Sqrt(ax * ax + ay * ay), bl = Math.Sqrt(bx * bx + by * by);
        if (al == 0 || bl == 0 || Math.Abs(ax * bx + ay * by) / (al * bl) < .96)
        {
            return false;
        }

        double dx = (b.X1 + b.X2 - a.X1 - a.X2) * width / 2;
        double dy = (b.Y1 + b.Y2 - a.Y1 - a.Y2) * height / 2;
        double distance = Math.Sqrt(dx * dx + dy * dy);
        double radius = Math.Max(a.Radius, b.Radius) * Math.Max(width, height);
        return distance > radius * 2 && distance < Math.Max(al, bl) * 2.5 && Math.Abs(dx * ay - dy * ax) / al < radius * 2.5;
    }

    private static void ClassifyCandidate(CancellationToken token, List<List<TrailCandidate>> result, PixelBuffer current, HashSet<TrailCandidate> supported, int i, TrailCandidate candidate)
    {
        token.ThrowIfCancellationRequested();
        candidate.HasTemporalSupport = supported.Contains(candidate) || result[i - 1].Concat(result[i + 1]).Any(other => Continues(candidate, other, current.Width, current.Height));
        if (candidate.Kind == TrailKind.Unknown && candidate.HasTemporalSupport)
        {
            candidate.Kind = TrailKind.Satellite;
        }

        // A long, thin isolated flash is a meteor candidate, not a continuing satellite.
        double length = Math.Sqrt(Math.Pow((candidate.X2 - candidate.X1) * current.Width, 2) + Math.Pow((candidate.Y2 - candidate.Y1) * current.Height, 2));
        if (candidate.Kind == TrailKind.Unknown && !candidate.HasTemporalSupport && length >= Math.Max(80, Math.Max(current.Width, current.Height) * .06) && candidate.Confidence >= .8)
        {
            candidate.Kind = TrailKind.Asteroid;
        }

        candidate.IsEnabled = candidate.HasTemporalSupport || candidate.Kind == TrailKind.Asteroid;
    }

    private void RecoverSupportedGaps(IReadOnlyList<string> paths, IProgress<TrailAnalysisProgress>? progress, CancellationToken token, List<List<TrailCandidate>> result, ref int candidates, CaptureGeometry?[] geometry, PixelBuffer current)
    {
        // A dim segment may fall below the first-pass threshold. Only revisit it when
        // two neighbouring detections define the same trajectory through the missing frame.
        for (int i = 2; i < result.Count - 2; i++)
        {
            token.ThrowIfCancellationRequested();
            (TrailCandidate a, TrailCandidate b)[] gaps;
            FindMissingLinks(result, current, i, out gaps);
            if (gaps.Length == 0)
            {
                continue;
            }

            progress?.Report(new(paths.Count - 2, paths.Count, paths[i], TrailAnalysisPhase.RecoveringGaps, candidates));
            PixelBuffer p = codec.Decode(paths[i - 1], TemporalTrailCleaner.AnalysisDimension);
            token.ThrowIfCancellationRequested();
            PixelBuffer cframe = codec.Decode(paths[i], TemporalTrailCleaner.AnalysisDimension);
            token.ThrowIfCancellationRequested();
            PixelBuffer n = codec.Decode(paths[i + 1], TemporalTrailCleaner.AnalysisDimension);
            int starRadius = geometry[i]?.StarDisplacementRadius(cframe.Width, cframe.Height, geometry[i - 1], geometry[i + 1]) ?? 1;
            var recovered = TemporalTrailCleaner.Detect(p, cframe, n, token, excessThreshold: 4, stellarMotionRadius: starRadius).Where(c => gaps.Any(g => Continues(g.a, c, cframe.Width, cframe.Height) && Continues(c, g.b, cframe.Width, cframe.Height))).ToList();
            int oldCount = result[i].Count;
            var ordinary = TemporalTrailCleaner.MergeFragments(result[i].Where(t => !t.RequiresSequenceSupport).Concat(recovered).ToList(), cframe.Width, cframe.Height);
            result[i] = ordinary.Concat(result[i].Where(t => t.RequiresSequenceSupport && !ordinary.Any(o => Covers(o, t, cframe.Width, cframe.Height)))).ToList();
            candidates += result[i].Count - oldCount;
        }
    }

    private static void RetainSupportedFragments(CancellationToken token, List<List<TrailCandidate>> result, PixelBuffer current, HashSet<TrailCandidate> supported)
    {
        for (int i = 1; i < result.Count - 1; i++)
        {
            token.ThrowIfCancellationRequested();
            var anchors = result[i].Where(t => t.Kind == TrailKind.Aircraft && !t.RequiresSequenceSupport && result[i - 1].Concat(result[i + 1]).Any(other => Continues(t, other, current.Width, current.Height))).ToArray();
            foreach (var fragment in result[i].Where(t => t.RequiresSequenceSupport && t.Kind == TrailKind.Aircraft && anchors.Any(anchor => IsOccludedExtension(anchor, t, current.Width, current.Height))))
            {
                // Small saturated flashes need a subpixel allowance when their
                // reduced-resolution mask is projected onto the original pixels.
                fragment.Radius += .75 / Math.Max(current.Width, current.Height);
                supported.Add(fragment);
            }

            result[i].RemoveAll(t => t.RequiresSequenceSupport && !supported.Contains(t));
        }
    }

    private static void FindSupportedTrack(CancellationToken token, List<List<TrailCandidate>> result, int[] starRadii, PixelBuffer current, HashSet<TrailCandidate> supported, int i, TrailCandidate a)
    {
        foreach (var b in result[i + 1].Where(b => ShortLink(a, b, current.Width, current.Height, Math.Max(starRadii[i], starRadii[i + 1]))))
        {
            foreach (var c in result[i + 2].Where(c => ShortLink(b, c, current.Width, current.Height, Math.Max(starRadii[i + 1], starRadii[i + 2])) && Steady(a, b, c, current.Width, current.Height)))
            {
                foreach (var d in result[i + 3].Where(d => ShortLink(c, d, current.Width, current.Height, Math.Max(starRadii[i + 2], starRadii[i + 3])) && Steady(b, c, d, current.Width, current.Height)))
                {
                    AcceptAlignedTrack(token, current, supported, a, b, c, d);
                }
            }
        }
    }

    private static void ClassifySequence(IReadOnlyList<string> paths, IProgress<TrailAnalysisProgress>? progress, CancellationToken token, List<List<TrailCandidate>> result, int candidates, PixelBuffer current, HashSet<TrailCandidate> supported)
    {
        for (int i = 1; i < result.Count - 1; i++)
        {
            token.ThrowIfCancellationRequested();
            progress?.Report(new(paths.Count - 2, paths.Count, paths[i], TrailAnalysisPhase.CheckingContinuity, candidates));
            foreach (TrailCandidate candidate in result[i])
            {
                ClassifyCandidate(token, result, current, supported, i, candidate);
            }

            progress?.Report(new(paths.Count - 2, paths.Count, paths[i], TrailAnalysisPhase.CheckingContinuity, candidates, result[i].Select(t => t.Snapshot()).ToArray()));
        }
    }

    private static void FindMissingLinks(List<List<TrailCandidate>> result, PixelBuffer current, int i, out (TrailCandidate a, TrailCandidate b)[] gaps)
    {
        gaps = (
            from a in result[i - 1]
            from b in result[i + 1]
            where !a.RequiresSequenceSupport && !b.RequiresSequenceSupport && Continues(a, b, current.Width, current.Height) && !result[i].Any(c => !c.RequiresSequenceSupport && Continues(a, c, current.Width, current.Height) && Continues(c, b, current.Width, current.Height))
            select (a, b)).ToArray();
    }

    private static void SupportSequenceTracks(Action<int> report, CancellationToken token, List<List<TrailCandidate>> result, int[] starRadii, PixelBuffer current, HashSet<TrailCandidate> supported)
    {
        for (int i = 1; i < result.Count - 4; i++)
        {
            token.ThrowIfCancellationRequested();
            report(i);
            foreach (var a in result[i])
            {
                FindSupportedTrack(token, result, starRadii, current, supported, i, a);
            }
        }
    }

    private static void AcceptAlignedTrack(CancellationToken token, PixelBuffer current, HashSet<TrailCandidate> supported, TrailCandidate a, TrailCandidate b, TrailCandidate c, TrailCandidate d)
    {
        token.ThrowIfCancellationRequested();
        if (!AlignedTrack(a, b, c, d, current.Width, current.Height))
        {
            return;
        }

        supported.UnionWith([a, b, c, d]);
    }
}

