using System.IO;
using System.Text;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class RawTemperatureTests
{
    private static void Check(bool value, string message)
    {
        if (!value) { throw new InvalidOperationException(message); }
    }

    public static Task Run()
    {
        var layers = new DevelopLayers();
        new CaptureWhiteBalance(4070, TemperatureOrigin.Camera).Attach(layers);
        var image = new LinearImage(1, 1);
        image.Data[0] = .4f; image.Data[1] = .3f; image.Data[2] = .2f;
        Check(layers.IsNeutral && Numeric.NearlyEqual(layers.Full.TemperatureKelvin, 4070), "Capture temperature changed neutral settings or is not shown.");
        layers.Full.TemperatureKelvin = 4070;
        Check(BasicDevelop.Apply(image, layers.Full).Data.SequenceEqual(image.Data), "Capture Kelvin must reproduce the original without changing its pixels.");
        layers.Full.TemperatureKelvin = 5000;
        var warm = BasicDevelop.Apply(image, layers.Full);
        Check(warm.Data[0] > image.Data[0] && warm.Data[2] < image.Data[2], "Temperature must be relative to capture, not 6500 K.");
        var restored = JsonSerializer.Deserialize<DevelopLayers>(JsonSerializer.Serialize(layers))!;
        Check(BasicDevelop.Apply(image, restored.Full).Data.SequenceEqual(warm.Data), "Capture reference did not survive persistence.");
        var old = new DevelopLayers { Full = new() { TemperatureKelvin = 5000 } };
        var oldPixels = BasicDevelop.Apply(image, old.Full).Data;
        new CaptureWhiteBalance(4070, TemperatureOrigin.Camera).Attach(old);
        Check(BasicDevelop.Apply(image, old.Full).Data.SequenceEqual(oldPixels), "Adding metadata silently changed a legacy project's reference.");
        Check(Numeric.NearlyEqual(RawCaptureTemperature.MakerTemperature(FujiMaker(0x0ff0, 4500)) ?? 0, 4500), "Fuji manual Kelvin not read.");
        Check(RawCaptureTemperature.MakerTemperature(FujiMaker(0, 4500)) is null, "Stale Fuji manual Kelvin used for Auto.");
        Check(RawCaptureTemperature.MakerTemperature(FujiMaker(0x0ff0, 0)) is null, "Invalid camera Kelvin accepted.");
        Check(ColorTemperature.EstimateIlluminant(0, 0, 0) is null, "Invalid camera calibration returned a temperature.");
        Check(ColorTemperature.EstimateIlluminant(double.NaN, 1, 1) is null, "Non-finite camera data returned a temperature.");
        MalformedMetadata();
        return Task.CompletedTask;
    }

    private static byte[] FujiMaker(ushort mode, ushort kelvin)
    {
        using var stream = new MemoryStream();
        using var writer = new BinaryWriter(stream);
        writer.Write(Encoding.ASCII.GetBytes("FUJIFILM"));
        writer.Write(12u); writer.Write((ushort)2);
        foreach (var entry in new[] { (Tag: (ushort)0x1002, Value: mode), (Tag: (ushort)0x1005, Value: kelvin) })
        {
            writer.Write(entry.Tag); writer.Write((ushort)3); writer.Write(1u); writer.Write(entry.Value); writer.Write((ushort)0);
        }
        writer.Write(0u);
        return stream.ToArray();
    }

    private static void MalformedMetadata()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".nef");
        try
        {
            File.WriteAllBytes(path, [73, 73, 42, 0, 255, 255, 255, 255]);
            Check(RawCaptureTemperature.Read(path) is null, "Out-of-file TIFF offsets must fall back safely.");
            File.WriteAllBytes(path, [0]);
            Check(RawCaptureTemperature.Read(path) is null, "Truncated metadata must fall back safely.");
        }
        finally { File.Delete(path); }
    }

    public static void Review(string[] paths)
    {
        CaptureWhiteBalance? first = null;
        foreach (string path in paths)
        {
            var balance = RawImageCodec.ReadWhiteBalance(path);
            Check(balance is not null, "No capture temperature for sample " + path);
            first ??= balance;
            var layers = new DevelopLayers();
            balance!.Attach(layers);
            var source = RawImageCodec.Decode(path, 800);
            Check(BasicDevelop.Apply(source, layers.Full).Data.SequenceEqual(source.Data), "Metadata changed the initial appearance.");
            layers.Full.TemperatureKelvin = balance.Kelvin;
            Check(BasicDevelop.Apply(source, layers.Full).Data.SequenceEqual(source.Data), "Selecting capture Kelvin changed original pixels.");
            var settings = new DevelopSettings { CaptureTemperature = first!.Kelvin, TemperatureKelvin = 5000 };
            var synced = MainWindowViewModel.DevelopForDestination(JsonSerializer.Serialize(settings), path);
            Check(Numeric.NearlyEqual(synced.TemperatureKelvin, 5000) && Numeric.NearlyEqual(synced.ReferenceTemperature, balance.Kelvin), "Sync copied the source camera reference onto the destination.");
            Console.WriteLine($"{Path.GetFileName(path)}: {balance.Kelvin:0} K ({balance.Origin}); neutral pixels exact; sync reference {synced.ReferenceTemperature:0} K.");
        }
    }
}
