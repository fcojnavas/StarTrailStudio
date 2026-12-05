namespace StarTrailStudio.Core.Models;

public sealed class ProjectDocument
{
    public const int CurrentFormatVersion = 4;
    public int FormatVersion { get; set; } = CurrentFormatVersion;
    public string Name { get; set; } = "Untitled project";
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ModifiedAt { get; set; } = DateTimeOffset.UtcNow;
    public List<StackVersion> StackVersions { get; set; } = [];
    public List<ImageFrame> Frames { get; init; } = [];
    public StackingSettings Stacking { get; init; } = new();
    public TimelapseSettings Timelapse { get; set; } = new();
    public AdvancedSettings Advanced { get; set; } = new();
    public SkyMask Sky { get; set; } = new();
    public DevelopSettings Develop { get; set; } = new();
    public DevelopLayers? Development { get; set; }
    public DevelopLayers GetDevelopment() => Development ?? new() { Full = Develop };
}
