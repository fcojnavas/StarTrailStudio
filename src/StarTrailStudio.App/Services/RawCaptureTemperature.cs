using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace StarTrailStudio.App.Services;

/// <summary>Reads capture tags, never Camera Raw XMP development temperatures.</summary>
internal static class RawCaptureTemperature
{
    public static double? Read(string path)
    {
        try
        {
            using var stream = File.OpenRead(path);
            long tiff = Path.GetExtension(path).Equals(".raf", StringComparison.OrdinalIgnoreCase) ? RafExif(stream) : 0;
            if (tiff < 0) { return null; }
            var maker = TiffMaker(stream, tiff);
            if (maker is null) { return null; }
            return MakerTemperature(maker);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or ArgumentException or OverflowException) { return null; }
    }

    private static byte[]? TiffMaker(Stream stream, long tiff)
    {
        var header = ReadAt(stream, tiff, 8);
        bool little = LittleEndian(header);
        if (U16(header.AsSpan(2), little) != 42) { return null; }
        var exif = Tag(stream, tiff, tiff + U32(header.AsSpan(4), little), little, 34665);
        return exif is null ? null : Tag(stream, tiff, tiff + U32(exif, little), little, 37500);
    }

    private static bool LittleEndian(ReadOnlySpan<byte> bytes)
    {
        if (bytes[0] == 'I' && bytes[1] == 'I') { return true; }
        if (bytes[0] == 'M' && bytes[1] == 'M') { return false; }
        throw new InvalidDataException("Invalid TIFF byte order.");
    }

    internal static double? MakerTemperature(byte[] maker)
    {
        using var stream = new MemoryStream(maker, false);
        if (maker.Length < 18) { return null; }
        if (Encoding.ASCII.GetString(maker, 0, 5) == "Nikon")
        {
            return NikonTemperature(stream, maker);
        }
        if (Encoding.ASCII.GetString(maker, 0, 8) == "FUJIFILM")
        {
            long ifd = U32(maker.AsSpan(8), true);
            var mode = Tag(stream, 0, ifd, true, 0x1002);
            // Fuji's manual Kelvin field can be stale when another WB mode is selected.
            if (mode is null || U16(mode, true) != 0x0ff0) { return null; }
            return Kelvin(Tag(stream, 0, ifd, true, 0x1005), true);
        }
        return null;
    }

    private static double? NikonTemperature(Stream stream, byte[] maker)
    {
        bool little = LittleEndian(maker.AsSpan(10));
        long ifd = 10 + U32(maker.AsSpan(14), little);
        var mode = Tag(stream, 10, ifd, little, 5);
        // 0x004f describes AUTO, not a manual Kelvin setting.
        if (mode is null || !Encoding.ASCII.GetString(mode).StartsWith("Auto", StringComparison.OrdinalIgnoreCase)) { return null; }
        return Kelvin(Tag(stream, 10, ifd, little, 0x004f), little);
    }

    private static double? Kelvin(byte[]? bytes, bool little)
    {
        if (bytes is null || bytes.Length != 2) { return null; }
        double value = U16(bytes, little);
        return value is >= 2000 and <= 25000 ? value : null;
    }

    private static byte[]? Tag(Stream stream, long origin, long ifd, bool little, int wanted)
    {
        int count = U16(ReadAt(stream, ifd, 2), little);
        if (count > 4096) { return null; }
        var entries = ReadAt(stream, ifd + 2, count * 12);
        for (int i = 0; i < count; i++)
        {
            var entry = entries.AsSpan(i * 12, 12);
            if (U16(entry, little) != wanted) { continue; }
            return Payload(stream, origin, entry, little);
        }
        return null;
    }

    private static byte[]? Payload(Stream stream, long origin, ReadOnlySpan<byte> entry, bool little)
    {
        int size = U16(entry[2..], little) switch { 1 or 2 or 7 => 1, 3 => 2, 4 => 4, _ => 0 };
        long length = (long)size * U32(entry[4..], little);
        if (length is < 1 or > 1048576) { return null; }
        return length <= 4 ? entry.Slice(8, (int)length).ToArray()
            : ReadAt(stream, origin + U32(entry[8..], little), (int)length);
    }

    private static long RafExif(Stream stream)
    {
        if (Encoding.ASCII.GetString(ReadAt(stream, 0, 16)) != "FUJIFILMCCD-RAW ") { return -1; }
        long jpeg = U32(ReadAt(stream, 84, 4), false);
        long end = jpeg + U32(ReadAt(stream, 88, 4), false);
        if (end > stream.Length || U16(ReadAt(stream, jpeg, 2), false) != 0xffd8) { return -1; }
        return FindExif(stream, jpeg, end);
    }

    private static long FindExif(Stream stream, long jpeg, long end)
    {
        long position = jpeg + 2;
        for (int n = 0; n < 256 && position + 4 <= end; n++)
        {
            var segment = ReadAt(stream, position, 4);
            int size = U16(segment.AsSpan(2), false);
            if (segment[0] != 0xff || size < 2 || position + 2 + size > end) { return -1; }
            if (IsExif(stream, position, segment[1], size)) { return position + 10; }
            if (segment[1] is 0xda or 0xd9) { return -1; }
            position += 2 + size;
        }
        return -1;
    }

    private static bool IsExif(Stream stream, long position, byte marker, int size) => marker == 0xe1 && size >= 8 && ReadAt(stream, position + 4, 6).AsSpan().SequenceEqual("Exif\0\0"u8);

    private static byte[] ReadAt(Stream stream, long position, int count)
    {
        if (position < 0 || position > stream.Length - count) { throw new InvalidDataException("Invalid RAW metadata offset."); }
        stream.Position = position;
        var bytes = new byte[count];
        stream.ReadExactly(bytes);
        return bytes;
    }
    private static ushort U16(ReadOnlySpan<byte> bytes, bool little) => little ? BinaryPrimitives.ReadUInt16LittleEndian(bytes) : BinaryPrimitives.ReadUInt16BigEndian(bytes);
    private static uint U32(ReadOnlySpan<byte> bytes, bool little) => little ? BinaryPrimitives.ReadUInt32LittleEndian(bytes) : BinaryPrimitives.ReadUInt32BigEndian(bytes);
}
