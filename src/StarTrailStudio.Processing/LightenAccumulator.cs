using System.Numerics;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

public sealed class LightenAccumulator
{
    private readonly byte[] _pixels;
    private bool _hasFrame;
    public LightenAccumulator(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);
        Width = width;
        Height = height;
        _pixels = GC.AllocateUninitializedArray<byte>(checked(width * height * PixelBuffer.BytesPerPixel));
    }

    public int Width { get; }
    public int Height { get; }

    public void Add(PixelBuffer frame, double weight = 1)
    {
        ArgumentNullException.ThrowIfNull(frame);
        if (!double.IsFinite(weight) || weight < 0 || weight > 1)
        {
            throw new ArgumentOutOfRangeException(nameof(weight));
        }

        if (frame.Width != Width || frame.Height != Height)
        {
            throw new ArgumentException("Every frame must have the same dimensions.", nameof(frame));
        }

        if (weight < 1)
        {
            AccumulateWeighted(frame, weight);
            _hasFrame = true;
            return;
        }

        if (!_hasFrame)
        {
            frame.Pixels.CopyTo(_pixels, 0);
            _hasFrame = true;
            return;
        }

        MaxBytes(_pixels, frame.Pixels);
    }

    public PixelBuffer Snapshot()
    {
        if (!_hasFrame)
        {
            throw new InvalidOperationException("At least one frame is required.");
        }

        return new PixelBuffer(Width, Height, (byte[])_pixels.Clone());
    }

    // Display-only sampling avoids cloning the native buffer for progress updates.
    public PixelBuffer Preview(int maximum = 2200)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(maximum);
        if (!_hasFrame)
        {
            throw new InvalidOperationException("At least one frame is required.");
        }

        if (Math.Max(Width, Height) <= maximum)
        {
            return Snapshot();
        }

        double scale = maximum / (double)Math.Max(Width, Height);
        int width = Math.Max(1, (int)Math.Round(Width * scale));
        int height = Math.Max(1, (int)Math.Round(Height * scale));
        byte[] pixels = new byte[checked(width * height * 4)];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int source = ((int)((long)y * Height / height) * Width + (int)((long)x * Width / width)) * 4;
                _pixels.AsSpan(source, 4).CopyTo(pixels.AsSpan((y * width + x) * 4, 4));
            }
        }

        return new PixelBuffer(width, height, pixels);
    }

    private static void MaxBytes(Span<byte> destination, ReadOnlySpan<byte> source)
    {
        int vectorSize = Vector<byte>.Count;
        int index = 0;
        int vectorEnd = destination.Length - vectorSize;
        for (; index <= vectorEnd; index += vectorSize)
        {
            var left = new Vector<byte>(destination.Slice(index, vectorSize));
            var right = new Vector<byte>(source.Slice(index, vectorSize));
            Vector.Max(left, right).CopyTo(destination.Slice(index, vectorSize));
        }

        for (; index < destination.Length; index++)
        {
            destination[index] = Math.Max(destination[index], source[index]);
        }
    }

    private void AccumulateWeighted(PixelBuffer frame, double weight)
    {
        if (!_hasFrame)
        {
            Array.Clear(_pixels);
        }

        for (int i = 0; i < _pixels.Length; i += 4)
        {
            for (int channel = 0; channel < 3; channel++)
            {
                _pixels[i + channel] = Math.Max(_pixels[i + channel], (byte)Math.Round(frame.Pixels[i + channel] * weight));
            }

            _pixels[i + 3] = Math.Max(_pixels[i + 3], frame.Pixels[i + 3]);
        }
    }
}
