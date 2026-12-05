using System.Globalization;

namespace StarTrailStudio.App.Services;
// Embedded Camera Raw XMP describes development, not necessarily the camera setting.
// In particular, IncrementalTemperature is a relative adjustment, never Kelvin.
public sealed record DevelopWhiteBalance(string? Mode, double? Temperature, double? Tint, double? IncrementalTemperature, double? IncrementalTint)
{
    public static DevelopWhiteBalance? Read(Func<string, object?> query)
    {
        double? Number(string name, double minimum, double maximum)
        {
            string? text = Convert.ToString(query(name), CultureInfo.InvariantCulture);
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double value) && double.IsFinite(value) && value >= minimum && value <= maximum ? value : null;
        }

        string? mode = query("WhiteBalance") as string;
        mode = mode?.Trim();
        if (mode is not null && !ModeNames.ContainsKey(mode)) { mode = null; }
        var result = new DevelopWhiteBalance(mode, Number("Temperature", 1000, 50000), Number("Tint", -150, 150), Number("IncrementalTemperature", -100, 100), Number("IncrementalTint", -100, 100));
        return result == new DevelopWhiteBalance(null, null, null, null, null) ? null : result;
    }

    public string Summary => BuildSummary();

    private string BuildSummary()
    {
        bool es = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        var parts = new List<string>();
        AddModeSummary(es, parts);
        if (Temperature is { } temperature)
        {
            parts.Add($"{temperature:0.#} K");
        }

        if (Tint is { } tint)
        {
            parts.Add($"{(es ? "Matiz" : "Tint")} {tint:+0.#;-0.#;0}");
        }

        if (IncrementalTemperature is { } relativeTemperature)
        {
            parts.Add($"{(es ? "Temperatura relativa" : "Relative temperature")} {relativeTemperature:+0.#;-0.#;0}");
        }

        if (IncrementalTint is { } relativeTint)
        {
            parts.Add($"{(es ? "Matiz relativo" : "Relative tint")} {relativeTint:+0.#;-0.#;0}");
        }

        return $"{(es ? "Revelado" : "Develop")}: {string.Join(" · ", parts)}";
    }

    private void AddModeSummary(bool es, List<string> parts)
    {
        if (Mode is not null)
        {
            parts.Add(es ? ModeNames.GetValueOrDefault(Mode, Mode) : Mode);
        }
    }
    private static readonly IReadOnlyDictionary<string, string> ModeNames = new Dictionary<string, string>
    {
        ["As Shot"] = "Como se ha tomado",
        ["Auto"] = "Automático",
        ["Custom"] = "Personalizado",
        ["Daylight"] = "Luz de día",
        ["Cloudy"] = "Nublado",
        ["Shade"] = "Sombra",
        ["Tungsten"] = "Tungsteno",
        ["Fluorescent"] = "Fluorescente",
        ["Flash"] = "Flash"
    };
}
