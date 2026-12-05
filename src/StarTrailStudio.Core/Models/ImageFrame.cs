namespace StarTrailStudio.Core.Models;

public sealed class ImageFrame
{
    public DevelopLayers Development { get; set; } = new();
    public SkyMask? DevelopMask { get; set; }
    // Null inherits sequence settings in older projects.
    public LightPollutionSettings? LightPollution { get; set; }
    public LightPollutionSettings? TimelapseLightPollution { get; set; }
    public required string FilePath { get; init; }
    public string FileName => Path.GetFileName(FilePath);
    public bool IsIncluded { get; set; } = true;
    public int PixelWidth { get; set; }
    public int PixelHeight { get; set; }
    public string ColorProfile { get; set; } = "Unknown";
    public DateTimeOffset? CapturedAt { get; set; }
    public FrameState State { get; set; } = FrameState.Ready;
    public List<TrailCandidate> Trails { get; set; } = [];
    public bool TrailsAnalyzed { get; set; }
    public bool StarsAnalyzed { get; set; }
    public int StarAnalysisVersion { get; set; }
    public string? TrailPreviousPath { get; set; }
    public string? TrailNextPath { get; set; }
}
