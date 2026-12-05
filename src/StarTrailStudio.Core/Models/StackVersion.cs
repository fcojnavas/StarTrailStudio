using System.Text.Json.Serialization;

namespace StarTrailStudio.Core.Models;

// Image payloads live in binary entries inside the project, never in JSON snapshots.
public sealed class StackVersion
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public int Number { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public int Width { get; init; }
    public int Height { get; init; }
    public ProjectDocument Settings { get; init; } = new();
    public DevelopLayers Development { get; set; } = new();
    public SkyMask Mask { get; set; } = new();
    public ImageRegion? Region { get; init; }
    [JsonIgnore] public float[] Pixels { get; set; } = [];
    [JsonIgnore] public float[]? Before { get; set; }
    [JsonIgnore] public float[]? Reconstruction { get; set; }
}
