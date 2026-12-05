using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public static class RegionalDevelop
{
    public static LinearImage Apply(LinearImage source, DevelopLayers settings, SkyMask mask, CancellationToken token = default, ImageRegion? region = null)
    {
        var full = BasicDevelop.Apply(source, settings.Full, token);
        if (settings.Sky.IsNeutral && settings.Ground.IsNeutral) { return full; }
        if (!mask.IsDefined) { throw new InvalidOperationException("Define una máscara de cielo para el revelado por zonas / Define a sky mask for regional development."); }
        var weights = MaskWeights(mask, source.Width, source.Height, region, token);
        var sky = settings.Sky.IsNeutral ? full : BasicDevelop.Apply(full, settings.Sky, token);
        var ground = settings.Ground.IsNeutral ? full : BasicDevelop.Apply(full, settings.Ground, token);
        // Both developed buffers are private copies; blending can reuse the sky buffer.
        var output = sky;
        ImageParallel.ForRows(source.Width, source.Height, (start, end) =>
        {
            for (int p = start * source.Width; p < end * source.Width; p++)
            {
                for (int c = 0; c < 3; c++) { output.Data[p * 3 + c] = sky.Data[p * 3 + c] * weights[p] + ground.Data[p * 3 + c] * (1 - weights[p]); }
            }
        }, token);
        return output;
    }

    private static float[] MaskWeights(SkyMask mask, int width, int height, ImageRegion? region, CancellationToken token)
    {
        if (region is null) { return SkyMaskRasterizer.Rasterize(mask, width, height, token); }
        region.Validate();
        int fullWidth = Math.Max(width, (int)Math.Round(width / region.Width));
        int fullHeight = Math.Max(height, (int)Math.Round(height / region.Height));
        var full = SkyMaskRasterizer.Rasterize(mask, fullWidth, fullHeight, token);
        var output = new float[width * height];
        for (int y = 0; y < height; y++)
        {
            token.ThrowIfCancellationRequested();
            int yy = Math.Clamp((int)((region.Y + (y + .5) / height * region.Height) * fullHeight), 0, fullHeight - 1);
            for (int x = 0; x < width; x++)
            {
                int xx = Math.Clamp((int)((region.X + (x + .5) / width * region.Width) * fullWidth), 0, fullWidth - 1);
                output[y * width + x] = full[yy * fullWidth + xx];
            }
        }
        return output;
    }
}
