using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public static class TemporalPhotometry
{
    public static double Measure(LinearImage image, ImageRegion region)
    {
        region.Validate();
        var samples = new List<float>();
        int step = Math.Max(1, Math.Min(image.Width, image.Height) / 200);
        for (int y = (int)(region.Y * image.Height); y < Math.Min(image.Height, (region.Y + region.Height) * image.Height); y += step)
        {
            for (int x = (int)(region.X * image.Width); x < Math.Min(image.Width, (region.X + region.Width) * image.Width); x += step)
            {
                samples.Add(image.Luminance(y * image.Width + x));
            }
        }

        samples.Sort();
        return Math.Log2(Math.Max(1e-6, samples.Count == 0 ? 0 : samples[samples.Count / 2]));
    }

    public static double[] Corrections(double[] levels, int radius)
    {
        var result = new double[levels.Length];
        // Local linear regression preserves a gradual ramp, including at sequence endpoints.
        for (int i = 0; i < levels.Length; i++)
        {
            double sw = 0, sx = 0, sy = 0, sxx = 0, sxy = 0;
            for (int j = Math.Max(0, i - radius); j <= Math.Min(levels.Length - 1, i + radius); j++)
            {
                double x = j - i, w = radius + 1 - Math.Abs(x);
                sw += w;
                sx += w * x;
                sy += w * levels[j];
                sxx += w * x * x;
                sxy += w * x * levels[j];
            }

            double den = sw * sxx - sx * sx;
            double target = den > 0 ? (sy * sxx - sx * sxy) / den : levels[i];
            result[i] = Math.Clamp(target - levels[i], -1, 1);
        }

        return result;
    }
}
