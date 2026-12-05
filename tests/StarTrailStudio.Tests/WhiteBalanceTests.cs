using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.Tests;

internal static class WhiteBalanceTests
{
    public static Task Run()
    {
        foreach (string format in new[]
        {
            "jpg",
            "tiff"
        }

        )
        {
            string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + "." + format);
            try
            {
                var metadata = new BitmapMetadata(format);
                string prefix = format == "jpg" ? "/xmp/" : "/ifd/xmp/";
                void Set(string name, string value) => metadata.SetQuery(prefix + "{wstr=http://ns.adobe.com/camera-raw-settings/1.0/}:" + name, value);
                Set("WhiteBalance", "Custom");
                Set("Temperature", "4000");
                Set("Tint", "-8");
                BitmapEncoder encoder = format == "jpg" ? new JpegBitmapEncoder() : new TiffBitmapEncoder();
                var bitmap = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, new byte[16], 8);
                encoder.Frames.Add(BitmapFrame.Create(bitmap, null, metadata, null));
                using (var stream = File.Create(path))
                {
                    encoder.Save(stream);
                }

                var photo = PhotoExif.Read(path);
                Check(photo.WhiteBalance is null, "Development must not invent a capture setting.");
                Check(photo.DevelopedWhiteBalance is { Mode: "Custom", Temperature: 4000, Tint: -8 }, $"Embedded {format} XMP was not read.");
                Check(photo.Summary.Contains("4000 K") && photo.Summary.Contains("-8"), "Development values were not displayed.");
            }
            finally
            {
                File.Delete(path);
            }
        }

        var values = new Dictionary<string, object?>
        {
            ["IncrementalTemperature"] = "25",
            ["IncrementalTint"] = "0"
        };
        var relative = DevelopWhiteBalance.Read(name => values.GetValueOrDefault(name));
        Check(relative is { Temperature: null, IncrementalTemperature: 25, IncrementalTint: 0 } && !relative.Summary.Contains(" K"), "Relative temperature was mislabeled as Kelvin or zero tint was lost.");
        values = new()
        {
            ["Temperature"] = "NaN",
            ["Tint"] = "invalid",
            ["WhiteBalance"] = "unexpected"
        };
        Check(DevelopWhiteBalance.Read(name => values.GetValueOrDefault(name)) is null, "Malformed values were accepted.");
        Check(DevelopWhiteBalance.Read(_ => null) is null, "Absent XMP must not invent development settings.");
        var culture = CultureInfo.CurrentUICulture;
        try
        {
            foreach (string language in new[]
            {
                "es",
                "en"
            }

            )
            {
                CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(language);
                string summary = new DevelopWhiteBalance("As Shot", 4000, -8, null, null).Summary;
                Check(summary.Contains(language == "es" ? "Revelado: Como se ha tomado" : "Develop: As Shot"), "Development label was not translated.");
            }
        }
        finally
        {
            CultureInfo.CurrentUICulture = culture;
        }

        return Task.CompletedTask;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
