namespace StarTrailStudio.Core.Models;

public enum DevelopProfile { Neutral, Color, Monochrome }
public enum WhiteBalancePreset { AsShot, Auto, Daylight, Cloudy, Shade, Tungsten, Fluorescent, Flash, Custom }

public sealed class DevelopSettings
{
    public DevelopProfile Profile { get; set; }
    public WhiteBalancePreset WhiteBalance { get; set; }
    public double Temperature { get; set; }
    public double? KelvinTemperature { get; set; }
    public double? CaptureTemperature { get; set; }
    public TemperatureOrigin TemperatureOrigin { get; set; }
    // Persisted separately: old projects retain their original 6500 K reference.
    public double ReferenceTemperature { get; set; } = ColorTemperature.Reference;
    [System.Text.Json.Serialization.JsonIgnore]
    public double TemperatureKelvin
    {
        get
        {
            if (KelvinTemperature is { } kelvin) { return kelvin; }
            double offset = Temperature + ColorTemperature.LegacyOffset(WhiteBalance);
            double red = WhiteBalance == WhiteBalancePreset.Custom ? RedBalance : 1;
            double blue = WhiteBalance == WhiteBalancePreset.Custom ? BlueBalance : 1;
            return ColorTemperature.Estimate(red * Math.Pow(2, offset / 100), blue * Math.Pow(2, -offset / 100), CaptureTemperature ?? ColorTemperature.Reference);
        }
        set
        {
            KelvinTemperature = value;
            ReferenceTemperature = CaptureTemperature ?? ColorTemperature.Reference;
            Temperature = 0;
            RedBalance = BlueBalance = 1;
            WhiteBalance = WhiteBalancePreset.Custom;
        }
    }
    public double Tint { get; set; }
    public double Exposure { get; set; }
    public double Contrast { get; set; }
    public double Highlights { get; set; }
    public double Shadows { get; set; }
    public double Whites { get; set; }
    public double Blacks { get; set; }
    public double Texture { get; set; }
    public double Clarity { get; set; }
    public double Dehaze { get; set; }
    public double Vibrance { get; set; }
    public double Saturation { get; set; }
    public bool BlackAndWhite { get; set; }
    public double RedBalance { get; set; } = 1;
    public double BlueBalance { get; set; } = 1;

    public bool IsNeutral => Profile == DevelopProfile.Neutral && WhiteBalance is WhiteBalancePreset.AsShot or WhiteBalancePreset.Custom
        && !BlackAndWhite && Values().All(v => Math.Abs(v) < 1e-12)
        && (KelvinTemperature is null || Math.Abs(KelvinTemperature.Value - ReferenceTemperature) < 1e-12)
        && Math.Abs(RedBalance - 1) < 1e-12 && Math.Abs(BlueBalance - 1) < 1e-12;

    private double[] Values() => [Temperature, Tint, Exposure, Contrast, Highlights, Shadows, Whites, Blacks, Texture, Clarity, Dehaze, Vibrance, Saturation];

    public void Validate()
    {
        if (!Enum.IsDefined(Profile) || !Enum.IsDefined(WhiteBalance) || Values().Any(v => !double.IsFinite(v) || Math.Abs(v) > 100)
            || Math.Abs(Exposure) > 5 || InvalidBalance()
            || InvalidKelvin())
        {
            throw new ArgumentException("Invalid development settings / Ajustes de revelado no válidos.");
        }
    }

    private bool InvalidBalance() => new[] { RedBalance, BlueBalance }.Any(v => !double.IsFinite(v) || v is < .1 or > 10);
    private bool InvalidKelvin() => new[] { KelvinTemperature, CaptureTemperature, ReferenceTemperature }
        .Any(k => k is { } value && (!double.IsFinite(value) || value is < 2000 or > 25000)) || !Enum.IsDefined(TemperatureOrigin);
}
