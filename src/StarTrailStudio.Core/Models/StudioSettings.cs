namespace StarTrailStudio.Core.Models;

public enum TimelapseMode
{
    Normal,
    Accumulative,
    Moving
}

public enum CometTailMode { Proportional, Fixed }

public enum GapMethod
{
    Off,
    Conservative,
    Advanced
}

public sealed record ImagePoint(double X, double Y);
public sealed record MaskStroke(List<ImagePoint> Points, double Radius, bool Erase);
public sealed class SkyMask
{
    public List<ImagePoint> Polygon { get; set; } = [];
    public List<MaskStroke> Strokes { get; set; } = [];
    public bool Inverted { get; set; }
    public double Feather { get; set; } = .003;
    public bool IsDefined => Polygon.Count >= 3 || Strokes.Any(s => !s.Erase);
}

public sealed class AdvancedSettings
{
    public SkyNoiseSettings SkyNoise { get; set; } = new();
    public LightPollutionSettings LightPollution { get; set; } = new();
    public bool Improved { get; set; }
    public GapMethod Gaps { get; set; }
    public double MaximumGapSeconds { get; set; } = 60;
    public double CadenceSeconds { get; set; } = 30;
}

public sealed class SkyNoiseSettings
{
    public bool Enabled { get; set; }
    public int Radius { get; set; } = 2;
    public double Strength { get; set; } = 60;
}

public sealed class LightPollutionSettings
{
    public bool Enabled { get; set; }
    public double Strength { get; set; } = 60;
    public double SkyExposure { get; set; }
    public SkyMask Mask { get; set; } = new() { Feather = .02 };
}

public sealed class ImageRegion
{
    public double X { get; set; }
    public double Y { get; set; }
    public double Width { get; set; } = 1;
    public double Height { get; set; } = 1;

    public void Validate()
    {
        if (!double.IsFinite(X + Y + Width + Height) || X < 0 || Y < 0 || Width <= 0 || Height <= 0 || X + Width > 1.000001 || Y + Height > 1.000001)
        {
            throw new ArgumentException("Invalid image region (coordinates must be between 0 and 1).");
        }
    }
}

public sealed class TimelapseSettings
{
    public AdvancedSettings Processing { get; set; } = new();
    public TimelapseMode Mode { get; set; }
    public int First { get; set; } = 1;
    public int Last { get; set; } // zero means the last included image
    public int Step { get; set; } = 1;
    public bool Reverse { get; set; }
    public int Fps { get; set; } = 25;
    public int Height { get; set; } = 1080; // zero = native, sequences only
    public int Window { get; set; } = 30;
    public bool Comet { get; set; }
    public double GrowthSeconds { get; set; } // zero = one output per selected input
    public double IntroSeconds { get; set; }
    public double HoldSeconds { get; set; }
    public CometTailMode CometTail { get; set; }
    public double CometLength { get; set; } = 100;
    public int CometTailFrames { get; set; } = 30;
    public double CometSoftness { get; set; } = 2;
    public double CometMinimum { get; set; }
    public double Exposure { get; set; }
    public bool Deflicker { get; set; }
    public bool UsePhotoDevelopment { get; set; }
    public int SmoothingRadius { get; set; } = 10;
    public ImageRegion Reference { get; set; } = new();
    public ImageRegion Crop { get; set; } = new();

    public int[] Select(int count)
    {
        ValidateSettings();
        Reference.Validate();
        Crop.Validate();
        int last = Last == 0 ? count : Math.Min(Last, count);
        if (last < First)
        {
            return [];
        }

        var indices = Enumerable.Range(First - 1, last - First + 1).Where(i => (i - First + 1) % Step == 0).ToArray();
        if (Reverse)
        {
            Array.Reverse(indices);
        }

        return indices;
    }
    private void ValidateSettings()
    {
        ValidateAnimationSettings();
        if (!Enum.IsDefined(Mode) || !new[]
        {
            24,
            25,
            30,
            50,
            60
        }.Contains(Fps) || !new[] { 0, 1080, 2160 }.Contains(Height) || First < 1 || Step < 1 || Window < 1 || SmoothingRadius < 1 || !double.IsFinite(Exposure) || Math.Abs(Exposure) > 10)
        {
            throw new ArgumentException("Invalid timelapse settings.");
        }

    }

    private void ValidateAnimationSettings()
    {
        if (!InRange(GrowthSeconds, 0, 3600) || !InRange(IntroSeconds, 0, 3600) || !InRange(HoldSeconds, 0, 3600)
            || !Enum.IsDefined(CometTail) || !InRange(CometLength, 1, 100) || CometTailFrames < 1
            || !InRange(CometSoftness, .1, 10) || !InRange(CometMinimum, 0, 100))
        {
            throw new ArgumentException("Invalid animation settings / Ajustes de animación no válidos.");
        }
    }

    private static bool InRange(double value, double minimum, double maximum) => double.IsFinite(value) && value >= minimum && value <= maximum;
}
