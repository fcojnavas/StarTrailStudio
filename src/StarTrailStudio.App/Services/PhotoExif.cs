using System.Globalization;
using System.IO;
using System.Windows.Media.Imaging;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Services;

public sealed record PhotoExif(DateTime? CapturedAt, double ExposureSeconds, double Aperture, uint Iso, double FocalLength35Mm, double FocalLengthMm = 0, ushort? WhiteBalance = null, DevelopWhiteBalance? DevelopedWhiteBalance = null, StarTrailStudio.Core.Models.CaptureWhiteBalance? CaptureBalance = null)
{
    public string Summary => $"{CapturedAt?.ToString("g") ?? "—"} · " + ExposureSummary + $" · ISO {(Iso > 0 ? Iso.ToString() : "—")} · f/{(Aperture > 0 ? Aperture.ToString("0.#") : "—")}" + (FocalLengthMm > 0 ? $" · {FocalLengthMm:0.#} mm" : "") + $" · {WhiteBalanceSummary}";

    public string WhiteBalanceSummary
    {
        get
        {
            bool spanish = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
            string mode = WhiteBalance switch
            {
                0 => spanish ? "Automático" : "Auto",
                1 => "Manual",
                _ => spanish ? "No disponible" : "Unavailable"
            };
            if (CaptureBalance is { } balance)
            {
                string temperature = $"{balance.Kelvin:0} K ({CaptureOriginLabel(balance, spanish)})";
                mode = WhiteBalance is null ? temperature : mode + " · " + temperature;
            }
            return $"{(spanish ? "Balance de blancos (captura)" : "White balance (capture)")}: {mode}" + (DevelopedWhiteBalance is { } developed ? $" · {developed.Summary}" : "");
        }
    }

    private static string CaptureOriginLabel(StarTrailStudio.Core.Models.CaptureWhiteBalance balance, bool spanish)
    {
        if (balance.Origin == StarTrailStudio.Core.Models.TemperatureOrigin.Camera) { return spanish ? "cámara" : "camera"; }
        return spanish ? "estimada" : "estimated";
    }

    // The exported pixels already include the embedded development white balance.
    // Keep this reference separate from the EXIF capture summary.
    public CaptureWhiteBalance? WhiteBalanceReference => DevelopedWhiteBalance?.Temperature is >= 2000 and <= 25000 and var temperature
        ? new CaptureWhiteBalance(temperature, TemperatureOrigin.EmbeddedDevelopment) : CaptureBalance;

    public static CaptureWhiteBalance? ReadWhiteBalance(string path)
    {
        if (RawImageCodec.Supports(path)) { return RawImageCodec.ReadWhiteBalance(path); }
        try { return Read(path).WhiteBalanceReference; }
        catch (Exception e) when (e is IOException or NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException) { return null; }
    }

    public static PhotoExif Read(string path)
    {
        if (RawImageCodec.Supports(path)) { return RawImageCodec.ReadExif(path); }
        using var stream = File.OpenRead(path);
        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
        var metadata = decoder.Frames[0].Metadata as BitmapMetadata;
        object? Query(int tag)
        {
            if (metadata is null)
            {
                return null;
            }

            foreach (string prefix in new[]
            {
                "/app1/ifd/exif/",
                "/ifd/exif/"
            }

            )
            {
                if (SafeQuery(metadata, prefix + "{ushort=" + tag + "}") is { } value)
                {
                    return value;
                }
            }

            return null;
        }

        DateTime? captured = DateTime.TryParseExact((Query(36867) as string)?.TrimEnd('\0'), "yyyy:MM:dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
        // EXIF WhiteBalance (0xa403) stores Auto/Manual, not a Kelvin temperature.
        // Keep missing or unsupported values distinct from Auto (zero).
        ushort? whiteBalance = Query(41987) is ushort wb && wb <= 1 ? wb : null;
        var developed = DevelopWhiteBalance.Read(name => CameraRawQuery(query => SafeQuery(metadata, query), name));
        return new(captured, Rational(Query(33434)), Rational(Query(33437)), Number(Query(34855)), Number(Query(41989)), Rational(Query(37386)), whiteBalance, developed);
    }

    private static object? SafeQuery(BitmapMetadata? metadata, string query)
    {
        try
        {
            return metadata?.GetQuery(query);
        }
        catch (Exception e) when (e is NotSupportedException or ArgumentException or System.Runtime.InteropServices.COMException)
        {
            return null;
        }
    }


    private static double Rational(object? value) => value is ulong r && (r >> 32) != 0 ? (uint)r / (double)(r >> 32) : 0;
    private static uint Number(object? value) => value switch
    {
        ushort n => n,
        uint n => n,
        ushort[] a when a.Length > 0 => a[0],
        _ => 0
    };
    private static object? CameraRawQuery(Func<string, object?> query, string name)
    {
        foreach (string prefix in new[]
        {
                "/xmp/",
                "/ifd/xmp/"
            }

        )
        {
            if (query(prefix + "{wstr=http://ns.adobe.com/camera-raw-settings/1.0/}:" + name) is { } value)
            {
                return value;
            }
        }

        return null;
    }


    private string ExposureSummary => ExposureSeconds switch
    {
        <= 0 => "— s",
        < 1 => $"1/{1 / ExposureSeconds:0.#} s",
        _ => $"{ExposureSeconds:0.###} s"
    };
}

