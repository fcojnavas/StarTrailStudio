using System.IO;
using System.Text.Json;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Services;

public sealed class PollutionPreset
{
    public bool Enabled { get; set; }
    public double Strength { get; set; }
    public double SkyExposure { get; set; }
    public double Feather { get; set; }

    public void Validate()
    {
        if (!double.IsFinite(Strength) || Strength is < 0 or > 100 || !double.IsFinite(SkyExposure) || SkyExposure is < -5 or > 5 || !double.IsFinite(Feather) || Feather is < 0 or > .25)
        {
            throw new InvalidDataException("Invalid light pollution preset.");
        }
    }
}

public sealed class AdjustmentPreset
{
    public string Name { get; set; } = "";
    public DevelopSettings? Development { get; set; }
    public PollutionPreset? Pollution { get; set; }
    public override string ToString() => Name;

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name) || Name.Length > 80 || (Development is null) == (Pollution is null))
        {
            throw new InvalidDataException("Invalid adjustment preset.");
        }
        Development?.Validate();
        Pollution?.Validate();
    }
}

public sealed class AdjustmentPresetStore(string? path = null)
{
    private readonly string _path = path ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StarTrail Studio", "Presets", "adjustments.json");
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public IReadOnlyList<AdjustmentPreset> Load()
    {
        if (!File.Exists(_path)) { return []; }
        var presets = JsonSerializer.Deserialize<List<AdjustmentPreset>>(File.ReadAllText(_path)) ?? throw new InvalidDataException("Invalid preset library.");
        Validate(presets);
        return presets.OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToArray();
    }

    public void Save(IReadOnlyList<AdjustmentPreset> presets)
    {
        Validate(presets);
        string fullPath = Path.GetFullPath(_path);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        string temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, JsonSerializer.Serialize(presets, JsonOptions));
            File.Move(temporary, fullPath, true);
        }
        finally { if (File.Exists(temporary)) { File.Delete(temporary); } }
    }

    private static void Validate(IReadOnlyList<AdjustmentPreset> presets)
    {
        foreach (var preset in presets) { preset.Validate(); }
        if (presets.Select(p => (p.Pollution is null ? "develop:" : "pollution:") + p.Name.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() != presets.Count)
        {
            throw new InvalidDataException("Duplicate preset names.");
        }
    }
}
