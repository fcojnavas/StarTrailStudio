namespace StarTrailStudio.App.Services;

public sealed record StackOptions
{
    public bool CometEnabled { get; init; }
    public double CometLength { get; init; } = 70;
    public bool CometBothEnds { get; init; }
    public bool AlignFrames { get; init; }
    public bool CropToCommonArea { get; init; } = true;
    public bool FillGaps { get; init; }
    public bool ReverseOrder { get; init; }
    public bool UseEndpointsAsReferences { get; init; }
}
