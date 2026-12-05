using System.IO;
using System.Security.Cryptography;
using System.Text;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.Tests;

internal static class RawDecodingTests
{
    public static Task Run()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".nef");
        try
        {
            // LibRaw identifies TIFF/DNG sensor data by content. The supported
            // extension exercises the app's RAW route without external camera files.
            WriteSensorFixture(path);
            byte[] original = SHA256.HashData(File.ReadAllBytes(path));
            var codec = new WpfImageCodec();
            var metadata = codec.ReadMetadata(path);
            var image = codec.DecodeLinear(path);
            Check(image.Width == 80 && image.Height == 64, "RAW sensor dimensions changed.");
            Check(metadata.Width == image.Width && metadata.Height == image.Height, "RAW metadata and decoded dimensions disagree.");
            Check(image.Data.Length == 80 * 64 * 3 && image.Data.All(v => float.IsFinite(v) && v >= 0), "Invalid linear RGB sensor output.");
            Check(Enumerable.Range(0, image.Width * image.Height).Select(p => image.Data[p * 3 + 1]).Distinct().Count() > 256, "RAW sensor precision collapsed to 8 bits.");
            double Sample(int x) => Enumerable.Range(0, 3).Sum(c => (double)image.Data[(32 * 80 + x) * 3 + c]);
            double left = Sample(16), middle = Sample(40), right = Sample(64);
            Check(left > 0 && middle > left && right > middle, "RAW sensor ramp was not preserved.");
            Check(Math.Abs((right - middle) / (middle - left) - 1) < .03, "RAW decoding changed linear sensor response.");
            var preview = codec.DecodeLinear(path, 40);
            Check(preview.Width == 40 && preview.Height == 32 && preview.Data.All(float.IsFinite), "Invalid reduced RAW output.");
            double fullMean = image.Data.Average(v => (double)v), previewMean = preview.Data.Average(v => (double)v);
            Check(Math.Abs(previewMean / fullMean - 1) < .03, "RAW preview exposure differs from full decoding.");
            Check(codec.DecodeLinear(path, 40).Data.SequenceEqual(preview.Data), "Cached RAW preview changed pixels.");
            Check(SHA256.HashData(File.ReadAllBytes(path)).SequenceEqual(original), "RAW decoding modified the source.");
            Console.WriteLine($"Synthetic RAW: {image.Width}x{image.Height}; mean={fullMean:F8}; preview={previewMean:F8}; ramp={left:F8},{middle:F8},{right:F8}");
        }
        finally { File.Delete(path); }
        return Task.CompletedTask;
    }

    private static void WriteSensorFixture(string path)
    {
        // Uncompressed 16-bit RGGB ramp, zero black, unity WB and D65 identity matrix.
        var tags = new List<(ushort Tag, ushort Type, uint Count, byte[] Data)>
        {
            (254, 4, 1, BitConverter.GetBytes(0u)),
            (256, 4, 1, BitConverter.GetBytes(80u)),
            (257, 4, 1, BitConverter.GetBytes(64u)),
            (258, 3, 1, BitConverter.GetBytes((ushort)16)),
            (259, 3, 1, BitConverter.GetBytes((ushort)1)),
            (262, 3, 1, BitConverter.GetBytes((ushort)32803)),
            (271, 2, 5, Encoding.ASCII.GetBytes("Test\0")),
            (272, 2, 10, Encoding.ASCII.GetBytes("Synthetic\0")),
            (273, 4, 1, new byte[4]),
            (274, 3, 1, BitConverter.GetBytes((ushort)1)),
            (277, 3, 1, BitConverter.GetBytes((ushort)1)),
            (278, 4, 1, BitConverter.GetBytes(64u)),
            (279, 4, 1, BitConverter.GetBytes(80u * 64 * 2)),
            (284, 3, 1, BitConverter.GetBytes((ushort)1)),
            (33421, 3, 2, [2, 0, 2, 0]),
            (33422, 1, 4, [0, 1, 1, 2]),
            (50706, 1, 4, [1, 4, 0, 0]),
            (50707, 1, 4, [1, 1, 0, 0]),
            (50708, 2, 15, Encoding.ASCII.GetBytes("Test Synthetic\0")),
            (50714, 3, 1, BitConverter.GetBytes((ushort)0)),
            (50717, 4, 1, BitConverter.GetBytes(65535u)),
            (50721, 10, 9, Enumerable.Range(0, 9).SelectMany(i => BitConverter.GetBytes(i % 4 == 0 ? 1 : 0).Concat(BitConverter.GetBytes(1))).ToArray()),
            (50728, 5, 3, Enumerable.Repeat(1u, 6).SelectMany(BitConverter.GetBytes).ToArray()),
            (50778, 3, 1, BitConverter.GetBytes((ushort)21))
        };
        int dataOffset = 8 + 2 + tags.Count * 12 + 4;
        int sensorOffset = dataOffset + tags.Where(t => t.Data.Length > 4).Sum(t => t.Data.Length + (t.Data.Length & 1));
        tags[8] = (273, 4, 1, BitConverter.GetBytes(sensorOffset));
        using var stream = File.Create(path);
        using var writer = new BinaryWriter(stream);
        writer.Write((ushort)0x4949); writer.Write((ushort)42); writer.Write(8u);
        writer.Write((ushort)tags.Count);
        foreach (var tag in tags)
        {
            writer.Write(tag.Tag); writer.Write(tag.Type); writer.Write(tag.Count);
            if (tag.Data.Length <= 4)
            {
                writer.Write(tag.Data); writer.Write(new byte[4 - tag.Data.Length]);
            }
            else
            {
                writer.Write(dataOffset);
                dataOffset += tag.Data.Length + (tag.Data.Length & 1);
            }
        }
        writer.Write(0u);
        foreach (byte[] data in tags.Where(t => t.Data.Length > 4).Select(t => t.Data))
        {
            writer.Write(data);
            if ((data.Length & 1) != 0) { writer.Write((byte)0); }
        }
        for (int y = 0; y < 64; y++)
        {
            for (int x = 0; x < 80; x++) { writer.Write((ushort)(4000 + x * 300 + y * 30)); }
        }
    }

    private static void Check(bool value, string message)
    {
        if (!value) { throw new InvalidOperationException(message); }
    }
}
