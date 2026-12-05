using System.IO;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class JpegTemperatureTests
{
    public static (string Name, Func<Task> Run)[] Cases() =>
    [
        ("JPEG embedded temperature preserves initial pixels and destination reference", Run)
    ];

    public static Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-jpeg-temperature-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            foreach (string format in new[] { "jpg", "tiff" })
            {
                string path = WriteFixture(directory, format, "4000");
                var exif = PhotoExif.Read(path);
                Check(exif.WhiteBalance is 1 && exif.CaptureBalance is null, "Development must remain distinct from EXIF capture metadata.");
                Check(exif.WhiteBalanceReference is { Kelvin: 4000, Origin: TemperatureOrigin.EmbeddedDevelopment }, "Embedded Kelvin did not become the raster reference.");
                var layers = new DevelopLayers();
                PhotoExif.ReadWhiteBalance(path)!.Attach(layers);
                Check(Numeric.NearlyEqual(layers.Full.TemperatureKelvin, 4000) && layers.IsNeutral, "Initial temperature must match metadata without introducing an adjustment.");
                var source = new WpfImageCodec().DecodeLinear(path);
                Check(BasicDevelop.Apply(source, layers.Full).Data.SequenceEqual(source.Data), "Attaching JPEG metadata changed its original pixels.");
                layers.Full.TemperatureKelvin = 4000;
                Check(BasicDevelop.Apply(source, layers.Full).Data.SequenceEqual(source.Data), "Selecting the embedded Kelvin must preserve exact samples.");
                layers.Full.TemperatureKelvin = 5000;
                var warmer = BasicDevelop.Apply(source, layers.Full).Data;
                Check(warmer[0] > source.Data[0] && warmer[2] < source.Data[2], "Kelvin changes must be relative to the JPEG reference.");
                var persisted = JsonSerializer.Deserialize<DevelopLayers>(JsonSerializer.Serialize(layers))!;
                Check(persisted.Full.TemperatureOrigin == TemperatureOrigin.EmbeddedDevelopment && BasicDevelop.Apply(source, persisted.Full).Data.SequenceEqual(warmer), "The embedded reference and result must survive project persistence.");
                var synced = MainWindowViewModel.DevelopForDestination(JsonSerializer.Serialize(new DevelopSettings { TemperatureKelvin = 5000, CaptureTemperature = 6500 }), path);
                Check(Numeric.NearlyEqual(synced.TemperatureKelvin, 5000) && Numeric.NearlyEqual(synced.ReferenceTemperature, 4000), "Synchronization must retain the target temperature and use the destination JPEG reference.");
                var legacy = new DevelopLayers { Full = new() { TemperatureKelvin = 5000 } };
                var before = BasicDevelop.Apply(source, legacy.Full).Data;
                exif.WhiteBalanceReference!.Attach(legacy);
                Check(BasicDevelop.Apply(source, legacy.Full).Data.SequenceEqual(before), "Metadata must not change adjustments in an existing project.");
            }
            foreach (string? invalid in new string?[] { null, "1500", "30000", "NaN" })
            {
                string path = WriteFixture(directory, "jpg", invalid);
                Check(PhotoExif.ReadWhiteBalance(path) is null, "Missing, relative or out-of-range temperature must not invent Kelvin.");
            }
            return Task.CompletedTask;
        }
        finally { Directory.Delete(directory, true); }
    }

    private static string WriteFixture(string directory, string format, string? temperature)
    {
        string path = Path.Combine(directory, Guid.NewGuid() + "." + format);
        var metadata = new BitmapMetadata(format);
        string prefix = format == "jpg" ? "/xmp/" : "/ifd/xmp/";
        metadata.SetQuery((format == "jpg" ? "/app1/ifd/exif/" : "/ifd/exif/") + "{ushort=41987}", (ushort)1);
        string ns = "{wstr=http://ns.adobe.com/camera-raw-settings/1.0/}:";
        metadata.SetQuery(prefix + ns + "WhiteBalance", "Custom");
        metadata.SetQuery(prefix + ns + "Tint", "-8");
        metadata.SetQuery(prefix + ns + "IncrementalTemperature", "25");
        if (temperature is not null) { metadata.SetQuery(prefix + ns + "Temperature", temperature); }
        byte[] pixels = [75, 100, 120, 255, 75, 100, 120, 255, 75, 100, 120, 255, 75, 100, 120, 255];
        var bitmap = BitmapSource.Create(2, 2, 96, 96, PixelFormats.Bgra32, null, pixels, 8);
        BitmapEncoder encoder = format == "jpg" ? new JpegBitmapEncoder() : new TiffBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap, null, metadata, null));
        using var stream = File.Create(path); encoder.Save(stream);
        return path;
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
