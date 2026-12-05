namespace StarTrailStudio.Processing;

public sealed record SkyNoiseFrameReport(int Index, int AvailableNeighbors, int AlignedNeighbors, int ReducedPixels, int SkyPixels);

public sealed record SkyNoiseReductionReport(int TotalFrames, IReadOnlyList<SkyNoiseFrameReport> Frames)
{
    public int ReducedFrames => Frames.Count(frame => frame.ReducedPixels > 0);
    public int SkippedFrames => Frames.Count - ReducedFrames;
    public double Coverage => Frames.Sum(frame => (double)frame.ReducedPixels) / Math.Max(1, Frames.Sum(frame => (double)frame.SkyPixels));
}
