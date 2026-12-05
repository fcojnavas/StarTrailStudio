namespace StarTrailStudio.Core.Models;

public enum TemperatureOrigin { Relative, Camera, Estimated, EmbeddedDevelopment }

public sealed record CaptureWhiteBalance(double Kelvin, TemperatureOrigin Origin)
{
    public void Attach(DevelopLayers layers)
    {
        foreach (var settings in new[] { layers.Full, layers.Sky, layers.Ground })
        {
            settings.CaptureTemperature = Kelvin;
            settings.TemperatureOrigin = Origin;
        }
    }
}
