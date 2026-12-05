namespace StarTrailStudio.Core.Models;

public enum GroundStackingMethod
{
    Lighten,
    RejectionMean,
    Darken,
    SingleFrame
}

public sealed class StackingSettings
{
    // Null preserves the foreground behavior of projects saved before this setting existed.
    public GroundStackingMethod? GroundMethod { get; set; }
    public GroundStackingMethod SkyMethod { get; set; } = GroundStackingMethod.Lighten;
    public string ReferenceFramePath { get; set; } = "";
    public bool UsesReference => SkyMethod == GroundStackingMethod.SingleFrame || GroundMethod == GroundStackingMethod.SingleFrame;
    public bool ReverseOrder { get; set; }
    public bool CumulativeEnabled { get; set; }
    public string CumulativeDirectory { get; set; } = "";
    public string CumulativeFormat { get; set; } = "png";
    public int CumulativeEvery { get; set; } = 1;
    public bool CometEnabled { get; set; }
    public bool CometBothEnds { get; set; }
    public double CometLength { get; set; } = 70;
    public bool AlignFrames { get; set; }
    public bool CropToCommonArea { get; set; }
    public bool FillGaps { get; set; }
    public double GapFillStrength { get; set; } = 0.5;
    public bool RemoveNonStellarTrails { get; set; }
    public bool UseEndpointsAsReferences { get; set; } = true;
    public bool RemoveAircraft { get; set; } = true;
    public bool RemoveSatellites { get; set; } = true;
    public bool RemoveStars { get; set; }
    public bool RemoveAsteroids { get; set; } = true;
    public bool RemoveUnknownTrails { get; set; } = true;
}
