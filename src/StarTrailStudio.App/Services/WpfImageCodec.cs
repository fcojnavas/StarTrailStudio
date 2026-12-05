using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;

public sealed record ImageMetadata(int Width, int Height, string ColorProfile, DateTimeOffset LastModified);
public sealed class WpfImageCodec : IImageCodec
{
    private static readonly float[] Linear16 = Enumerable.Range(0, 65536).Select(i => LinearImage.ToLinear(i / 65535d)).ToArray();
    public LinearImage DecodeLinear(string path, int? maximum = null)
    {
        if (RawImageCodec.Supports(path)) { return RawImageCodec.Decode(path, maximum); }
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapFrame frame = decoder.Frames[0];
        BitmapSource source = frame;
        if (source.Format != PixelFormats.Rgb48)
        {
            source = new FormatConvertedBitmap(source, PixelFormats.Rgb48, null, 0);
        }

        // WIC performs ICC conversion at 16-bit precision before the sRGB transfer is removed.
        if (frame.ColorContexts is { Count: > 0 })
        {
            source = new ColorConvertedBitmap(source, frame.ColorContexts[0], new ColorContext(PixelFormats.Rgb48), PixelFormats.Rgb48);
        }
        else if (source.Format != PixelFormats.Rgb48)
        {
            source = new FormatConvertedBitmap(source, PixelFormats.Rgb48, null, 0);
        }

        if (maximum is int max && Math.Max(source.PixelWidth, source.PixelHeight) > max)
        {
            double scale = max / (double)Math.Max(source.PixelWidth, source.PixelHeight);
            source = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        }

        if (source.Format != PixelFormats.Rgb48)
        {
            source = new FormatConvertedBitmap(source, PixelFormats.Rgb48, null, 0);
        }

        var raw = new ushort[checked(source.PixelWidth * source.PixelHeight * 3)];
        source.CopyPixels(raw, source.PixelWidth * 6, 0);
        var image = new LinearImage(source.PixelWidth, source.PixelHeight);
        ImageParallel.ForRows(image.Width, image.Height, (start, end) =>
        {
            for (int i = start * image.Width * 3; i < end * image.Width * 3; i++)
            {
                image.Data[i] = Linear16[raw[i]];
            }
        });

        return image;
    }

    public void EncodeLinear(LinearImage image, string path, int quality = 90)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is not (".tif" or ".tiff"))
        {
            Encode(image.ToPixels(), path, quality);
            return;
        }

        var raw = new ushort[image.Data.Length];
        ImageParallel.ForRows(image.Width, image.Height, (start, end) =>
        {
            for (int i = start * image.Width * 3; i < end * image.Width * 3; i++)
            {
                raw[i] = (ushort)Math.Clamp(Math.Round(LinearImage.ToSrgb(image.Data[i]) * 65535), 0, 65535);
            }
        });

        var bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, PixelFormats.Rgb48, null, raw, image.Width * 6);
        var encoder = new TiffBitmapEncoder
        {
            Compression = TiffCompressOption.Zip
        };
        encoder.Frames.Add(BitmapFrame.Create(bitmap, null, null, new System.Collections.ObjectModel.ReadOnlyCollection<ColorContext>([new ColorContext(PixelFormats.Rgb48)])));
        SaveImage(encoder, path);
    }

    public ImageMetadata ReadMetadata(string path)
    {
        if (RawImageCodec.Supports(path)) { return RawImageCodec.ReadMetadata(path); }
        using FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        BitmapFrame frame = decoder.Frames[0];
        string profile = frame.ColorContexts?.FirstOrDefault()?.ProfileUri?.ToString() ?? "sRGB / untagged";
        return new ImageMetadata(frame.PixelWidth, frame.PixelHeight, profile, File.GetLastWriteTimeUtc(path));
    }

    public PixelBuffer Decode(string path, int? maxDimension = null)
    {
        if (RawImageCodec.Supports(path)) { return RawImageCodec.Decode(path, maxDimension).ToPixels(); }
        using FileStream stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        BitmapDecoder decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
        BitmapSource source = decoder.Frames[0];
        if (maxDimension is int maximum && Math.Max(source.PixelWidth, source.PixelHeight) > maximum)
        {
            double scale = maximum / (double)Math.Max(source.PixelWidth, source.PixelHeight);
            source = new TransformedBitmap(source, new ScaleTransform(scale, scale));
        }

        if (source.Format != PixelFormats.Bgra32)
        {
            source = new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);
        }

        int stride = checked(source.PixelWidth * PixelBuffer.BytesPerPixel);
        byte[] pixels = GC.AllocateUninitializedArray<byte>(checked(stride * source.PixelHeight));
        source.CopyPixels(pixels, stride, 0);
        return new PixelBuffer(source.PixelWidth, source.PixelHeight, pixels);
    }

    // Preview-only: ask WIC to decode at display resolution instead of decoding the
    // entire sensor image and then scaling it. Detection/export keep their existing path.
    public PixelBuffer DecodePreview(string path, int maximum = 2200)
    {
        if (RawImageCodec.Supports(path)) { return RawImageCodec.Decode(path, maximum).ToPixels(); }
        var metadata = ReadMetadata(path);
        using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        var image = new BitmapImage();
        image.BeginInit();
        image.CacheOption = BitmapCacheOption.OnLoad;
        image.StreamSource = stream;
        if (Math.Max(metadata.Width, metadata.Height) > maximum)
        {
            double scale = maximum / (double)Math.Max(metadata.Width, metadata.Height);
            image.DecodePixelWidth = Math.Max(1, (int)Math.Round(metadata.Width * scale));
            image.DecodePixelHeight = Math.Max(1, (int)Math.Round(metadata.Height * scale));
        }

        image.EndInit();
        BitmapSource source = image.Format == PixelFormats.Bgra32 ? image : new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
        byte[] pixels = new byte[checked(source.PixelWidth * source.PixelHeight * 4)];
        source.CopyPixels(pixels, source.PixelWidth * 4, 0);
        return new PixelBuffer(source.PixelWidth, source.PixelHeight, pixels);
    }

    public BitmapSource ToBitmapSource(PixelBuffer buffer)
    {
        BitmapSource source = BitmapSource.Create(buffer.Width, buffer.Height, 96, 96, PixelFormats.Bgra32, null, buffer.Pixels, buffer.Stride);
        source.Freeze();
        return source;
    }

    public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90)
    {
        BitmapSource source = ToBitmapSource(buffer);
        BitmapEncoder encoder = Path.GetExtension(path).ToLowerInvariant() switch
        {
            ".png" => new PngBitmapEncoder(),
            ".tif" or ".tiff" => new TiffBitmapEncoder
            {
                Compression = TiffCompressOption.Zip
            },
            _ => new JpegBitmapEncoder
            {
                QualityLevel = Math.Clamp(jpegQuality, 10, 100)
            }
        };
        encoder.Frames.Add(BitmapFrame.Create(source));
        SaveImage(encoder, path);
    }

    private static void SaveImage(BitmapEncoder encoder, string path)
    {
        string destination = Path.GetFullPath(path);
        string temporary = Path.Combine(Path.GetDirectoryName(destination)!, $".{Guid.NewGuid():N}.tmp");
        bool created = false;
        try
        {
            using (var stream = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                encoder.Save(stream);
            }
            File.Move(temporary, destination, true);
        }
        finally
        {
            if (created && File.Exists(temporary)) { File.Delete(temporary); }
        }
    }
}
