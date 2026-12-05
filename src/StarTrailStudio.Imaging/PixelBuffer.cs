namespace StarTrailStudio.Imaging;

public sealed class PixelBuffer
{
    public PixelBuffer(int width, int height, byte[] pixels)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        int expectedLength = checked(width * height * BytesPerPixel);
        if (pixels.Length != expectedLength)
        {
            throw new ArgumentException($"Expected {expectedLength} bytes, received {pixels.Length}.", nameof(pixels));
        }

        Width = width;
        Height = height;
        Pixels = pixels;
    }

    public const int BytesPerPixel = 4;
    public int Width { get; }
    public int Height { get; }
    public int Stride => checked(Width * BytesPerPixel);
    public byte[] Pixels { get; }
}
