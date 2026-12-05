using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using StarTrailStudio.Imaging;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Services;

/// <summary>LibRaw 0.22.3 Win64 C API. All raw handles belong to one operation/thread.</summary>
internal static class RawImageCodec
{
    private const string Library = "StarTrails.LibRaw";
    public static string? LibraryVersion => Marshal.PtrToStringAnsi(Native.libraw_version());
    private static readonly object PreviewGate = new();
    private static readonly Dictionary<string, LinearImage> Previews = [];
    private static readonly Dictionary<string, CaptureWhiteBalance?> Balances = [];

    public static CaptureWhiteBalance? ReadWhiteBalance(string path)
    {
        if (!Supports(path)) { return null; }
        var file = new FileInfo(path);
        string key = file.FullName + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks;
        lock (Balances)
        {
            if (Balances.TryGetValue(key, out var cached)) { return cached; }
            double? temperature = RawCaptureTemperature.Read(path);
            var origin = TemperatureOrigin.Camera;
            if (temperature is null)
            {
                using var raw = Open(path);
                temperature = EstimateTemperature(raw);
                origin = TemperatureOrigin.Estimated;
            }
            var result = temperature is { } kelvin ? new CaptureWhiteBalance(kelvin, origin) : null;
            if (Balances.Count >= 2048) { Balances.Clear(); }
            Balances[key] = result;
            return result;
        }
    }

    private static double? EstimateTemperature(RawHandle raw)
    {
        // Before processing, pre_mul is the daylight normalization associated with rgb_cam.
        // Inverse as-shot multipliers describe the neutral patch in camera RGB.
        var cameraWhite = new double[3];
        for (int c = 0; c < 3; c++)
        {
            float capture = Native.libraw_get_cam_mul(raw, c), daylight = Native.libraw_get_pre_mul(raw, c);
            if (!float.IsFinite(capture + daylight) || capture <= 0 || daylight <= 0) { return null; }
            cameraWhite[c] = daylight / capture;
        }
        var rgb = new double[3];
        for (int row = 0; row < 3; row++)
        {
            for (int column = 0; column < 3; column++) { rgb[row] += Native.libraw_get_rgb_cam(raw, row, column) * cameraWhite[column]; }
        }
        return ColorTemperature.EstimateIlluminant(rgb[0], rgb[1], rgb[2]);
    }
    static RawImageCodec()
    {
        NativeLibrary.SetDllImportResolver(typeof(RawImageCodec).Assembly, (name, assembly, _) =>
            name == Library ? NativeLibrary.Load(Path.Combine(AppContext.BaseDirectory, "Resources", "LibRaw", "libraw.dll"),
                assembly, DllImportSearchPath.UseDllDirectoryForDependencies | DllImportSearchPath.System32) : IntPtr.Zero);
    }

    public static bool Supports(string path) => Path.GetExtension(path).ToLowerInvariant() is ".nef" or ".raf" or ".arw" or ".srf" or ".sr2" or ".crw" or ".cr2" or ".cr3";

    private static RawHandle Open(string path)
    {
        if (!Environment.Is64BitProcess) { throw new NotSupportedException("RAW requires 64-bit Windows / RAW requiere Windows de 64 bits."); }
        var raw = Native.libraw_init(0);
        if (raw.IsInvalid) { raw.Dispose(); throw new InvalidOperationException("Cannot initialize LibRaw / No se puede inicializar LibRaw."); }
        try { Check(Native.libraw_open_wfile(raw, Path.GetFullPath(path))); return raw; }
        catch { raw.Dispose(); throw; }
    }

    public static LinearImage Decode(string path, int? maximum)
    {
        if (maximum is not (> 0 and <= 2200)) { return DecodeCore(path, maximum); }
        var file = new FileInfo(path);
        string key = file.FullName + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks + "|" + maximum;
        lock (PreviewGate)
        {
            if (Previews.TryGetValue(key, out var cached)) { return cached.Copy(); }
            var image = DecodeCore(path, maximum);
            while (Previews.Count > 0 && Previews.Values.Sum(p => (long)p.Data.Length * sizeof(float)) + (long)image.Data.Length * sizeof(float) > 96L * 1024 * 1024)
            {
                Previews.Remove(Previews.Keys.First());
            }
            Previews[key] = image;
            return image.Copy();
        }
    }

    private static LinearImage DecodeCore(string path, int? maximum)
    {
        using var raw = Open(path);
        Native.libraw_set_output_color(raw, 1); // linear sRGB primaries, not sensor RGB
        Native.libraw_set_output_bps(raw, 16);
        Native.libraw_set_gamma(raw, 0, 1);
        Native.libraw_set_gamma(raw, 1, 1);
        Native.libraw_set_no_auto_bright(raw, 1);
        Native.libraw_set_adjust_maximum_thr(raw, 0);
        Native.libraw_set_demosaic(raw, maximum is null ? 3 : 0);
        Native.libraw_set_highlight(raw, 1);
        // Keep camera white balance; no per-frame automatic exposure or white balance.
        for (int c = 0; c < 4; c++)
        {
            float multiplier = Native.libraw_get_cam_mul(raw, c);
            if (multiplier > 0) { Native.libraw_set_user_mul(raw, c, multiplier); }
        }
        Check(Native.libraw_unpack(raw));
        Check(Native.libraw_dcraw_process(raw));
        float brightness = HighlightNormalizationGain(Enumerable.Range(0, 4)
            .Select(c => Native.libraw_get_pre_mul(raw, c)).ToArray());
        IntPtr memory = Native.libraw_dcraw_make_mem_image(raw, out int error);
        try
        {
            Check(error);
            if (memory == IntPtr.Zero) { throw new InvalidDataException("LibRaw returned no image / LibRaw no devolvió una imagen."); }
            var image = CopyImage(memory, brightness);
            if (maximum is > 0 && Math.Max(image.Width, image.Height) > maximum)
            {
                double scale = maximum.Value / (double)Math.Max(image.Width, image.Height);
                image = image.Resample(Math.Max(1, (int)Math.Round(image.Width * scale)), Math.Max(1, (int)Math.Round(image.Height * scale)));
            }
            return image;
        }
        finally { if (memory != IntPtr.Zero) { Native.libraw_dcraw_clear_mem(memory); } }
    }

    internal static float HighlightNormalizationGain(ReadOnlySpan<float> multipliers)
    {
        // LibRaw highlight=1 normalizes WB by its largest multiplier instead of the
        // smallest. Restore that exposure in floats, retaining values above white.
        // Use the actual processed WB (also covers cameras without as-shot WB).
        float minimum = float.PositiveInfinity, maximum = 0;
        foreach (float value in multipliers)
        {
            if (!float.IsFinite(value) || value <= 0) { return 1; }
            minimum = Math.Min(minimum, value);
            maximum = Math.Max(maximum, value);
        }
        float gain = maximum / minimum;
        return float.IsFinite(gain) && gain >= 1 ? gain : 1;
    }

    internal static LinearImage CopyImage(IntPtr memory, float brightness)
    {
        // libraw_processed_image_t: enum, height/width/colors/bits, byte count, data[1].
        int type = Marshal.ReadInt32(memory);
        int height = (ushort)Marshal.ReadInt16(memory, 4), width = (ushort)Marshal.ReadInt16(memory, 6);
        int colors = (ushort)Marshal.ReadInt16(memory, 8), bits = (ushort)Marshal.ReadInt16(memory, 10);
        int bytes = Marshal.ReadInt32(memory, 12);
        if (type != 2 || colors != 3 || bits != 16 || bytes != checked(width * height * 6))
        {
            throw new InvalidDataException("Unsupported RAW output / Salida RAW no compatible.");
        }
        var image = new LinearImage(width, height);
        var row = new short[width * 3];
        for (int y = 0; y < height; y++)
        {
            Marshal.Copy(memory + 16 + y * width * 6, row, 0, row.Length);
            for (int x = 0; x < row.Length; x++) { image.Data[y * row.Length + x] = (ushort)row[x] / 65535f * brightness; }
        }
        return image;
    }

    public static ImageMetadata ReadMetadata(string path)
    {
        using var raw = Open(path);
        Check(Native.libraw_adjust_sizes_info_only(raw));
        int width = Native.libraw_get_iwidth(raw), height = Native.libraw_get_iheight(raw);
        // adjust_sizes_info_only already applies the orientation to iwidth/iheight.
        return new(width, height, "RAW → linear sRGB (LibRaw 0.22.3)", File.GetLastWriteTimeUtc(path));
    }

    public static PhotoExif ReadExif(string path)
    {
        using var raw = Open(path);
        IntPtr pointer = Native.libraw_get_imgother(raw);
        var values = new float[4];
        Marshal.Copy(pointer, values, 0, 4); // ISO, shutter, aperture, focal length
        long timestamp = Marshal.ReadInt64(pointer, 16);
        DateTime? captured = timestamp > 0 ? DateTime.SpecifyKind(DateTimeOffset.FromUnixTimeSeconds(timestamp).UtcDateTime, DateTimeKind.Unspecified) : null;
        return new(captured, values[1], values[2], (uint)Math.Max(0, values[0]), 0, values[3], CaptureBalance: ReadWhiteBalance(path));
    }

    private static void Check(int error)
    {
        if (error != 0)
        {
            string reason = Marshal.PtrToStringAnsi(Native.libraw_strerror(error)) ?? error.ToString();
            throw new InvalidDataException($"Cannot decode RAW / No se puede decodificar el RAW: {reason}");
        }
    }

    private sealed class RawHandle : SafeHandleZeroOrMinusOneIsInvalid
    {
        public RawHandle() : base(true) { }
        protected override bool ReleaseHandle() { Native.libraw_close(handle); return true; }
    }

    private static class Native
    {
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern RawHandle libraw_init(uint flags);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr libraw_version();
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_close(IntPtr raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Unicode)] internal static extern int libraw_open_wfile(RawHandle raw, string path);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libraw_unpack(RawHandle raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libraw_dcraw_process(RawHandle raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libraw_adjust_sizes_info_only(RawHandle raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libraw_get_iwidth(RawHandle raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern int libraw_get_iheight(RawHandle raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr libraw_get_imgother(RawHandle raw);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern float libraw_get_cam_mul(RawHandle raw, int channel);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern float libraw_get_pre_mul(RawHandle raw, int channel);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern float libraw_get_rgb_cam(RawHandle raw, int row, int column);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_user_mul(RawHandle raw, int channel, float value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_output_color(RawHandle raw, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_output_bps(RawHandle raw, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_gamma(RawHandle raw, int index, float value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_no_auto_bright(RawHandle raw, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_adjust_maximum_thr(RawHandle raw, float value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_demosaic(RawHandle raw, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_set_highlight(RawHandle raw, int value);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr libraw_dcraw_make_mem_image(RawHandle raw, out int error);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern void libraw_dcraw_clear_mem(IntPtr image);
        [DllImport(Library, CallingConvention = CallingConvention.Cdecl)] internal static extern IntPtr libraw_strerror(int error);
    }
}
