using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

/// <summary>Non-destructive global development on scene-linear sRGB. No Adobe algorithms or profiles.</summary>
public static class BasicDevelop
{
    public static LinearImage Apply(LinearImage source, DevelopSettings settings, CancellationToken token = default)
    {
        settings.Validate();
        token.ThrowIfCancellationRequested();
        var image = source.Copy();
        if (settings.IsNeutral) { return image; }
        var balance = Balance(source, settings);
        double exposure = Math.Pow(2, settings.Exposure), contrastPower = ContrastPower(settings);
        ImageParallel.ForRows(image.Width, image.Height, (start, end) =>
        {
            for (int p = start * image.Width; p < end * image.Width; p++) { DevelopPixel(image, p, settings, balance, exposure, contrastPower); }
        }, token);
        ApplyPresence(image, settings, token);
        return image;
    }

    private static (double Red, double Green, double Blue) Balance(LinearImage source, DevelopSettings settings)
    {
        double temperature = settings.Temperature + ColorTemperature.LegacyOffset(settings.WhiteBalance);
        double red = settings.WhiteBalance == WhiteBalancePreset.Custom ? settings.RedBalance : 1;
        double blue = settings.WhiteBalance == WhiteBalancePreset.Custom ? settings.BlueBalance : 1;
        if (settings.WhiteBalance == WhiteBalancePreset.Auto)
        {
            (red, blue) = EstimateWhiteBalance(source);
        }
        if (settings.KelvinTemperature is { } kelvin)
        {
            var gains = ColorTemperature.Gains(kelvin, settings.ReferenceTemperature);
            red *= gains.Red;
            blue *= gains.Blue;
            temperature = 0;
        }
        return (red * Math.Pow(2, temperature / 100 + settings.Tint / 300), Math.Pow(2, -settings.Tint / 150), blue * Math.Pow(2, -temperature / 100 + settings.Tint / 300));
    }

    public static (double Red, double Blue) EstimateWhiteBalance(LinearImage image)
    {
        double r = 0, g = 0, b = 0;
        int step = Math.Max(1, image.Width * image.Height / 50000);
        for (int p = 0; p < image.Width * image.Height; p += step)
        {
            int k = p * 3;
            float max = Math.Max(image.Data[k], Math.Max(image.Data[k + 1], image.Data[k + 2]));
            if (max is < .005f or > .95f) { continue; }
            r += image.Data[k]; g += image.Data[k + 1]; b += image.Data[k + 2];
        }
        return Math.Min(r, Math.Min(g, b)) <= 1e-8 ? (1, 1) : (Math.Clamp(g / r, .1, 10), Math.Clamp(g / b, .1, 10));
    }

    private static void DevelopPixel(LinearImage image, int p, DevelopSettings s, (double Red, double Green, double Blue) balance, double exposure, double contrastPower)
    {
        int k = p * 3;
        double r = Math.Max(0, image.Data[k] * balance.Red * exposure), g = Math.Max(0, image.Data[k + 1] * balance.Green * exposure), b = Math.Max(0, image.Data[k + 2] * balance.Blue * exposure);
        double l = .2126 * r + .7152 * g + .0722 * b;
        double tone = Tone(l, s, contrastPower);
        double gain = l > 1e-10 ? tone / l : 0;
        r = l > 1e-10 ? r * gain : tone;
        g = l > 1e-10 ? g * gain : tone;
        b = l > 1e-10 ? b * gain : tone;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b));
        double saturation = max > 0 ? (max - min) / max : 0;
        double amount = (1 + s.Saturation / 100) * (1 + s.Vibrance / 100 * (1 - saturation));
        if (s.BlackAndWhite || s.Profile == DevelopProfile.Monochrome) { amount = 0; }
        image.Data[k] = (float)Math.Max(0, tone + (r - tone) * amount);
        image.Data[k + 1] = (float)Math.Max(0, tone + (g - tone) * amount);
        image.Data[k + 2] = (float)Math.Max(0, tone + (b - tone) * amount);
    }

    internal static double Tone(double l, DevelopSettings s) => Tone(l, s, ContrastPower(s));

    private static double ContrastPower(DevelopSettings s)
    {
        double contrast = s.Contrast / 100 + (s.Profile == DevelopProfile.Color ? .08 : 0);
        return Math.Pow(2, contrast * .5);
    }

    private static double Tone(double l, DevelopSettings s, double contrastPower)
    {
        double tone = l > 0 ? .18 * Math.Pow(l / .18, contrastPower) : 0;
        double shadowWeight = 1 / (1 + Math.Pow(l / .15, 2));
        double highlightWeight = l * l / (l * l + .25);
        double whiteWeight = l * l / (l * l + .64);
        tone *= Math.Pow(2, (s.Shadows * shadowWeight + s.Highlights * highlightWeight + s.Whites * whiteWeight) / 100);
        tone = Math.Max(0, tone + s.Blacks / 100 * .035 * Math.Exp(-l / .12));
        return tone;
    }

    private static void ApplyPresence(LinearImage image, DevelopSettings settings, CancellationToken token)
    {
        if (Math.Abs(settings.Texture) + Math.Abs(settings.Clarity) + Math.Abs(settings.Dehaze) < 1e-10) { return; }
        var light = new float[image.Width * image.Height];
        for (int p = 0; p < light.Length; p++) { light[p] = image.Luminance(p); }
        int scale = Math.Max(1, (int)Math.Round(Math.Max(image.Width, image.Height) / 1600d));
        var fine = Blur(light, image.Width, image.Height, scale * 2, token);
        var coarse = Blur(light, image.Width, image.Height, scale * 16, token);
        ImageParallel.ForRows(image.Width, image.Height, (start, end) =>
        {
            for (int p = start * image.Width; p < end * image.Width; p++)
            {
                double l = light[p];
                double target = Math.Max(0, l + (l - fine[p]) * settings.Texture / 100 * .7 + (l - coarse[p]) * settings.Clarity / 100);
                double haze = settings.Dehaze / 100;
                target = Math.Max(0, (target - .015 * haze) / (1 - .5 * haze));
                double gain = l > 1e-10 ? target / l : 0;
                for (int c = 0; c < 3; c++) { image.Data[p * 3 + c] = (float)(l > 1e-10 ? image.Data[p * 3 + c] * gain : target); }
            }
        }, token);
    }

    private static float[] Blur(float[] source, int width, int height, int radius, CancellationToken token)
    {
        var horizontal = new float[source.Length];
        var output = new float[source.Length];
        ImageParallel.ForRows(width, height, (start, end) =>
        {
            for (int y = start; y < end; y++) { BlurLine(source, horizontal, y * width, 1, width, radius); }
        }, token);
        ImageParallel.ForColumns(width, height, (start, end) =>
        {
            for (int x = start; x < end; x++) { BlurLine(horizontal, output, x, width, height, radius); }
        }, token);
        return output;
    }

    private static void BlurLine(float[] source, float[] output, int offset, int stride, int length, int radius)
    {
        double sum = 0;
        for (int i = -radius; i < length; i++)
        {
            if (i + radius < length) { sum += source[offset + (i + radius) * stride]; }
            if (i - radius - 1 >= 0) { sum -= source[offset + (i - radius - 1) * stride]; }
            if (i >= 0) { output[offset + i * stride] = (float)(sum / (Math.Min(length - 1, i + radius) - Math.Max(0, i - radius) + 1)); }
        }
    }

    public static DevelopSettings AutoTone(LinearImage source, DevelopSettings current)
    {
        current.Validate();
        AutoToneAnalysis.Fit(source, current, Balance(source, current));
        return current;
    }
}
