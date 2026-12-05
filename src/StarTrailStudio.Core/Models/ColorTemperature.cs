namespace StarTrailStudio.Core.Models;

/// <summary>Approximate Planckian white balance on already balanced linear sRGB, referenced to 6500 K.</summary>
public static class ColorTemperature
{
    public const double Reference = 6500;

    public static (double Red, double Blue) Gains(double kelvin, double referenceKelvin = Reference)
    {
        var white = White(kelvin);
        var reference = White(referenceKelvin);
        return (reference.Red / white.Red, reference.Blue / white.Blue);
    }

    private static (double Red, double Blue) White(double kelvin)
    {
        if (!double.IsFinite(kelvin) || kelvin is < 2000 or > 25000) { throw new ArgumentOutOfRangeException(nameof(kelvin)); }
        // Kang et al. (2002), CCT -> CIE xy polynomial, followed by XYZ -> linear sRGB.
        // Equations: https://colour.readthedocs.io/en/develop/_modules/colour/temperature/kang2002.html
        double t = 1000 / kelvin;
        double x = kelvin <= 4000 ? -.2661239 * t * t * t - .2343589 * t * t + .8776956 * t + .179910
            : -3.0258469 * t * t * t + 2.1070379 * t * t + .2226347 * t + .24039;
        double y = kelvin switch
        {
            <= 2222 => -1.1063814 * x * x * x - 1.34811020 * x * x + 2.18555832 * x - .20219683,
            <= 4000 => -.9549476 * x * x * x - 1.37418593 * x * x + 2.09137015 * x - .16748867,
            _ => 3.0817580 * x * x * x - 5.8733867 * x * x + 3.75112997 * x - .37001483
        };
        double X = x / y, Z = (1 - x - y) / y;
        double green = -.969266 * X + 1.8760108 + .041556 * Z;
        return ((3.2404542 * X - 1.5371385 - .4985314 * Z) / green,
            (.0556434 * X - .2040259 + 1.0572252 * Z) / green);
    }

    public static double Estimate(double red, double blue, double referenceKelvin = Reference)
    {
        double low = 2000, high = 25000, ratio = red / blue;
        for (int i = 0; i < 40; i++)
        {
            double middle = (low + high) / 2;
            var gain = Gains(middle, referenceKelvin);
            if (gain.Red / gain.Blue < ratio) { low = middle; } else { high = middle; }
        }
        return Math.Round((low + high) / 2);
    }

    public static double? EstimateIlluminant(double red, double green, double blue)
    {
        if (!double.IsFinite(red + green + blue) || Math.Min(red, Math.Min(green, blue)) <= 0) { return null; }
        var target = Uv(red, green, blue);
        double bestDistance = double.PositiveInfinity, bestKelvin = 0;
        // Nearest Planckian locus in CIE 1960 UCS; unlike R/B alone this accounts for green.
        for (int kelvin = 2000; kelvin <= 25000; kelvin += 10)
        {
            var white = White(kelvin);
            var point = Uv(white.Red, 1, white.Blue);
            double distance = Math.Pow(point.U - target.U, 2) + Math.Pow(point.V - target.V, 2);
            if (distance < bestDistance) { bestDistance = distance; bestKelvin = kelvin; }
        }
        return bestDistance <= .0025 && bestKelvin is > 2000 and < 25000 ? bestKelvin : null;
    }

    private static (double U, double V) Uv(double r, double g, double b)
    {
        double x = .4124564 * r + .3575761 * g + .1804375 * b;
        double y = .2126729 * r + .7151522 * g + .0721750 * b;
        double z = .0193339 * r + .1191920 * g + .9503041 * b;
        double denominator = x + 15 * y + 3 * z;
        return (4 * x / denominator, 6 * y / denominator);
    }

    public static double LegacyOffset(WhiteBalancePreset preset) => preset switch
    {
        WhiteBalancePreset.Cloudy => 10, WhiteBalancePreset.Shade => 20, WhiteBalancePreset.Tungsten => -35,
        WhiteBalancePreset.Fluorescent => -15, WhiteBalancePreset.Flash => 5, _ => 0
    };
}
