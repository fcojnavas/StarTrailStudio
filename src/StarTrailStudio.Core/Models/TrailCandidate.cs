namespace StarTrailStudio.Core.Models;

public enum TrailKind
{
    Unknown,
    Aircraft,
    Satellite,
    Asteroid,
    Star
}

/// <summary>Coordinates are normalized to image size so review and export share a mask.</summary>
public sealed class TrailCandidate
{
    public TrailCandidate Snapshot() => (TrailCandidate)MemberwiseClone();
    public double X1 { get; set; }
    public double Y1 { get; set; }
    public double X2 { get; set; }
    public double Y2 { get; set; }
    public double Radius { get; set; }
    public double Confidence { get; set; }
    public bool IsEnabled { get; set; } = true;
    public bool HasTemporalSupport { get; set; }
    public bool RequiresSequenceSupport { get; set; }
    public TrailKind Kind { get; set; }
}
