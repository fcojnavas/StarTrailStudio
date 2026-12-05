namespace StarTrailStudio.Imaging;
/// <summary>Scene-linear sRGB primaries, RGB float32. Alpha is intentionally not a processing channel.</summary>
public sealed class LinearImage
{
    private static readonly float[] Linear8 = Enumerable.Range(0, 256).Select(value => ToLinear(value / 255d)).ToArray();
    public int Width { get; }
    public int Height { get; }
    public float[] Data { get; }

    public LinearImage(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        Data = new float[checked(width * height * 3)];
    }

    public LinearImage(int width, int height, float[] data)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        if (data.Length != checked(width * height * 3)) { throw new ArgumentException("Invalid RGB sample count.", nameof(data)); }
        Width = width;
        Height = height;
        Data = data;
    }

    public LinearImage Copy()
    {
        var r = new LinearImage(Width, Height);
        Data.CopyTo(r.Data, 0);
        return r;
    }

    public static float ToLinear(double v) => (float)(v <= .04045 ? v / 12.92 : Math.Pow((v + .055) / 1.055, 2.4));
    public static double ToSrgb(float v) => v <= .0031308 ? Math.Max(0, v) * 12.92 : 1.055 * Math.Pow(v, 1 / 2.4) - .055;
    public float Luminance(int pixel) => .2126f * Data[pixel * 3] + .7152f * Data[pixel * 3 + 1] + .0722f * Data[pixel * 3 + 2];
    public PixelBuffer ToPixels()
    {
        var p = new byte[Width * Height * 4];
        ImageParallel.ForRows(Width, Height, (start, end) =>
        {
            for (int i = start * Width; i < end * Width; i++)
            {
                for (int c = 0; c < 3; c++)
                {
                    p[i * 4 + 2 - c] = (byte)Math.Clamp(Math.Round(ToSrgb(Data[i * 3 + c]) * 255), 0, 255);
                }
                p[i * 4 + 3] = 255;
            }
        });

        return new(Width, Height, p);
    }

    public static LinearImage FromPixels(PixelBuffer p)
    {
        var r = new LinearImage(p.Width, p.Height);
        ImageParallel.ForRows(p.Width, p.Height, (start, end) =>
        {
            for (int i = start * p.Width; i < end * p.Width; i++)
            {
                for (int c = 0; c < 3; c++)
                {
                    r.Data[i * 3 + c] = Linear8[p.Pixels[i * 4 + 2 - c]];
                }
            }
        });

        return r;
    }

    public void Expose(double stops)
    {
        if (stops == 0) { return; }
        float gain = (float)Math.Pow(2, stops);
        ImageParallel.ForRows(Width, Height, (start, end) =>
        {
            for (int i = start * Width * 3; i < end * Width * 3; i++)
            {
                Data[i] *= gain;
            }
        });
    }

    public LinearImage Resample(int width, int height, double x = 0, double y = 0, double cropWidth = 1, double cropHeight = 1)
    {
        var r = new LinearImage(width, height);
        var horizontal = new (int Index, float Fraction)[width];
        for (int u = 0; u < width; u++)
        {
            double sx = Math.Clamp((x + (u + .5) / width * cropWidth) * Width - .5, 0, Width - 1);
            horizontal[u] = ((int)sx, (float)(sx - (int)sx));
        }
        ImageParallel.ForRows(width, height, (start, end) =>
        {
            for (int v = start; v < end; v++)
            {
                double sy = Math.Clamp((y + (v + .5) / height * cropHeight) * Height - .5, 0, Height - 1);
                int iy = (int)sy;
                float fy = (float)(sy - iy);
                for (int u = 0; u < width; u++)
                {
                    var (ix, fx) = horizontal[u];
                    for (int c = 0; c < 3; c++)
                    {
                        float a = Data[(iy * Width + ix) * 3 + c], b = Data[(iy * Width + Math.Min(ix + 1, Width - 1)) * 3 + c];
                        float d = Data[(Math.Min(iy + 1, Height - 1) * Width + ix) * 3 + c], e = Data[(Math.Min(iy + 1, Height - 1) * Width + Math.Min(ix + 1, Width - 1)) * 3 + c];
                        r.Data[(v * width + u) * 3 + c] = (a + (b - a) * fx) * (1 - fy) + (d + (e - d) * fx) * fy;
                    }
                }
            }

        });
        return r;
    }
}
