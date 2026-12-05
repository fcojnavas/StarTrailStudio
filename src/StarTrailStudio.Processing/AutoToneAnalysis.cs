using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

/// <summary>Fits the existing tone controls to robust luminance percentiles, without changing color or detail.</summary>
internal static class AutoToneAnalysis
{
    private static readonly double[] Percentiles = [.01, .05, .25, .5, .75, .95, .99];
    private static readonly double[] Targets = [.005, .025, .08, .18, .4, .7, .95];
    private static readonly double[] Limits = [5, 40, 80, 80, 60, 40];

    public static void Fit(LinearImage source, DevelopSettings settings, (double Red, double Green, double Blue) balance)
    {
        int count = source.Width * source.Height;
        int step = Math.Max(1, (count + 49999) / 50000);
        var samples = new List<double>();
        for (int p = 0; p < count; p += step)
        {
            int k = p * 3;
            double l = .2126 * Math.Max(0, source.Data[k] * balance.Red)
                + .7152 * Math.Max(0, source.Data[k + 1] * balance.Green)
                + .0722 * Math.Max(0, source.Data[k + 2] * balance.Blue);
            if (double.IsFinite(l)) { samples.Add(l); }
        }
        samples.Sort();
        var values = new double[6];
        Assign(settings, values);
        if (samples.Count == 0 || samples[^1] <= 1e-8) { return; }
        var quantiles = Percentiles.Select(q => samples[(int)((samples.Count - 1) * q)]).ToArray();
        if (quantiles[3] <= 1e-8) { return; }
        values[0] = Math.Clamp(Math.Log2(.18 / Math.Max(1e-6, quantiles[3])), -5, 5);
        Assign(settings, values);
        // Flat fields have no tonal structure to stretch.
        if (quantiles[^1] - quantiles[0] <= Math.Max(1e-6, quantiles[3] * .02)) { return; }
        foreach (double scale in new[] { 1d, .5, .25, .125 })
        {
            for (int pass = 0; pass < 4; pass++) { Refine(quantiles, values, settings, scale); }
        }
        for (int i = 1; i < values.Length; i++) { values[i] = Math.Round(values[i]); }
        Assign(settings, values);
    }

    private static void Refine(double[] quantiles, double[] values, DevelopSettings settings, double scale)
    {
        for (int control = 0; control < values.Length; control++)
        {
            double original = values[control], best = original;
            double bestScore = Score(quantiles, values, settings);
            double step = (control == 0 ? .5 : 20) * scale;
            foreach (int direction in new[] { -1, 1 })
            {
                // Keep true black black: the automatic black point may deepen, but never lift it.
                values[control] = Math.Clamp(original + direction * step, -Limits[control], control == 5 ? 0 : Limits[control]);
                Assign(settings, values);
                double score = Score(quantiles, values, settings);
                if (score < bestScore) { bestScore = score; best = values[control]; }
            }
            values[control] = best;
            Assign(settings, values);
        }
    }

    private static double Score(double[] quantiles, double[] values, DevelopSettings settings)
    {
        double score = 0;
        double exposure = Math.Pow(2, settings.Exposure);
        for (int i = 0; i < quantiles.Length; i++)
        {
            double tone = BasicDevelop.Tone(quantiles[i] * exposure, settings);
            double error = Math.Log2(Math.Max(.001, tone) / Targets[i]);
            score += error * error;
        }
        // Favor gentle adjustments when several controls can produce a similar curve.
        for (int i = 1; i < values.Length; i++) { score += .05 * Math.Pow(values[i] / Limits[i], 2); }
        return score;
    }

    private static void Assign(DevelopSettings settings, double[] values)
    {
        settings.Exposure = values[0];
        settings.Contrast = values[1];
        settings.Highlights = values[2];
        settings.Shadows = values[3];
        settings.Whites = values[4];
        settings.Blacks = values[5];
    }
}
