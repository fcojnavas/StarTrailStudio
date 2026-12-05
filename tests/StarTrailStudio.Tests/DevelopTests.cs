using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Runtime.InteropServices;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static class DevelopTests
{
    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    public static Task Run()
    {
        RawBrightness();
        KelvinBalance();
        AutoToneTests.Run();
        var image = new LinearImage(64, 32);
        for (int p = 0; p < image.Width * image.Height; p++)
        {
            float value = p / (float)(image.Width * image.Height);
            image.Data[p * 3] = value * 1.2f;
            image.Data[p * 3 + 1] = value * .7f;
            image.Data[p * 3 + 2] = value * .3f;
        }
        var original = image.Data.ToArray();
        Check(BasicDevelop.Apply(image, new()).Data.SequenceEqual(original), "Neutral development must be bit-exact.");
        var exposed = BasicDevelop.Apply(image, new() { Exposure = 1 });
        Check(exposed.Data.Zip(original).All(p => Math.Abs(p.First - p.Second * 2) < 1e-6), "Exposure must operate linearly and preserve highlight headroom.");
        var mono = BasicDevelop.Apply(image, new() { BlackAndWhite = true });
        Check(Enumerable.Range(0, 64 * 32).All(p => Numeric.NearlyEqual(mono.Data[p * 3], mono.Data[p * 3 + 1]) && Numeric.NearlyEqual(mono.Data[p * 3], mono.Data[p * 3 + 2])), "Monochrome output must have equal channels.");
        foreach (string property in new[] { "Temperature", "Tint", "Contrast", "Highlights", "Shadows", "Whites", "Blacks", "Texture", "Clarity", "Dehaze", "Vibrance", "Saturation" })
        {
            var settings = new DevelopSettings();
            typeof(DevelopSettings).GetProperty(property)!.SetValue(settings, 60d);
            var result = BasicDevelop.Apply(image, settings);
            Check(!result.Data.SequenceEqual(original), $"{property} did not affect pixels.");
            Check(result.Data.All(v => float.IsFinite(v) && v >= 0), $"{property} produced invalid samples.");
        }
        Check(image.Data.SequenceEqual(original), "Development modified its input.");
        var document = new ProjectDocument { Develop = new() { Exposure = .7, Texture = 20, WhiteBalance = WhiteBalancePreset.Custom, RedBalance = 1.2 } };
        var restored = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(document))!;
        Check(Numeric.NearlyEqual(restored.Develop.Exposure, .7) && Numeric.NearlyEqual(restored.Develop.RedBalance, 1.2), "Development settings did not persist.");
        Check(JsonSerializer.Deserialize<ProjectDocument>("{}")!.Develop.IsNeutral, "Old projects must retain neutral development.");
        using var cancel = new CancellationTokenSource();
        cancel.Cancel();
        bool stopped = false;
        try { BasicDevelop.Apply(image, document.Develop, cancel.Token); }
        catch (OperationCanceledException) { stopped = true; }
        Check(stopped, "Development ignored cancellation.");
        Regions();
        return Task.CompletedTask;
    }

    private static void Regions()
    {
        var image = new LinearImage(32, 32);
        Array.Fill(image.Data, .1f);
        var mask = new SkyMask { Feather = 0, Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] };
        var settings = new DevelopLayers { Full = new() { Exposure = 1 }, Sky = new() { Exposure = 1 }, Ground = new() { Exposure = -1 } };
        var result = RegionalDevelop.Apply(image, settings, mask);
        Check(Math.Abs(result.Data[0] - .4) < 1e-6 && Math.Abs(result.Data[^1] - .1) < 1e-6, "Sky and ground must be independent adjustments after global development.");
        mask.Inverted = true;
        result = RegionalDevelop.Apply(image, settings, mask);
        Check(Math.Abs(result.Data[0] - .1) < 1e-6 && Math.Abs(result.Data[^1] - .4) < 1e-6, "Inverted masks did not swap the regions.");
        mask.Inverted = false;
        mask.Feather = .12;
        result = RegionalDevelop.Apply(image, settings, mask);
        Check(result.Data.Any(v => v > .101 && v < .399), "Feathering must blend the regional results at the horizon.");
        mask.Feather = 0;
        result = RegionalDevelop.Apply(image, settings, mask, region: new() { Y = .5, Height = .5 });
        Check(result.Data.All(v => Math.Abs(v - .1) < 1e-6), "A ground-only crop reused the uncropped sky coordinates.");
        Check(image.Data.All(v => Numeric.NearlyEqual(v, .1f)), "Regional processing mutated the source.");
        bool rejected = false;
        try { RegionalDevelop.Apply(image, settings, new()); }
        catch (InvalidOperationException) { rejected = true; }
        Check(rejected, "Regional development silently applied without a sky mask.");
        var document = new ProjectDocument { Development = settings, Frames = { new() { FilePath = "photo.nef", Development = new() { Ground = new() { Exposure = .7 } } } } };
        var restored = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(document))!;
        Check(Numeric.NearlyEqual(restored.GetDevelopment().Sky.Exposure, 1) && Numeric.NearlyEqual(restored.Frames[0].Development.Ground.Exposure, .7), "Regional/photo development did not persist.");
        Check(Numeric.NearlyEqual(JsonSerializer.Deserialize<ProjectDocument>("{\"Develop\":{\"Exposure\":1.2}}")!.GetDevelopment().Full.Exposure, 1.2), "Legacy global development was not migrated.");
    }

    private static void RawBrightness()
    {
        Check(Numeric.NearlyEqual(RawImageCodec.HighlightNormalizationGain([1, 1, 1, 1]), 1), "Neutral WB changed exposure.");
        Check(Numeric.NearlyEqual(RawImageCodec.HighlightNormalizationGain([2, 1, 1.5f, 1]), 2), "Highlight protection exposure was not restored.");
        Check(Numeric.NearlyEqual(RawImageCodec.HighlightNormalizationGain([1, .5f, .75f, .5f]), 2), "WB normalization must be scale invariant.");
        foreach (float invalid in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
        {
            Check(Numeric.NearlyEqual(RawImageCodec.HighlightNormalizationGain([1, invalid, 1, 1]), 1), "Invalid WB must use neutral exposure.");
        }
        IntPtr memory = Marshal.AllocHGlobal(22);
        try
        {
            Marshal.WriteInt32(memory, 2);
            Marshal.WriteInt16(memory, 4, 1);
            Marshal.WriteInt16(memory, 6, 1);
            Marshal.WriteInt16(memory, 8, 3);
            Marshal.WriteInt16(memory, 10, 16);
            Marshal.WriteInt32(memory, 12, 6);
            Marshal.Copy(new short[] { 32767, 16384, -1 }, 0, memory + 16, 3);
            var image = RawImageCodec.CopyImage(memory, 2);
            Check(Math.Abs(image.Data[0] - 1) < .0001 && Math.Abs(image.Data[1] - .5) < .0001 && Numeric.NearlyEqual(image.Data[2], 2),
                "RAW exposure must preserve RGB ratios and highlight headroom above white.");
        }
        finally { Marshal.FreeHGlobal(memory); }
    }

    private static void KelvinBalance()
    {
        var image = new LinearImage(1, 1);
        Array.Fill(image.Data, .2f);
        var neutral = new DevelopSettings { TemperatureKelvin = 6500 };
        Check(neutral.IsNeutral && BasicDevelop.Apply(image, neutral).Data.SequenceEqual(image.Data), "6500 K must preserve the initial RGB balance exactly.");
        var cool = BasicDevelop.Apply(image, new() { TemperatureKelvin = 2850 });
        var warm = BasicDevelop.Apply(image, new() { TemperatureKelvin = 10000 });
        Check(cool.Data[0] < cool.Data[2] && warm.Data[0] > warm.Data[2], "Kelvin correction direction is reversed.");
        foreach (double kelvin in new[] { 2000d, 2222, 4000, 6500, 25000 })
        {
            var gains = ColorTemperature.Gains(kelvin);
            Check(double.IsFinite(gains.Red) && gains.Red > 0 && double.IsFinite(gains.Blue) && gains.Blue > 0, "Invalid Kelvin gains.");
            Check(Math.Abs(ColorTemperature.Estimate(gains.Red, gains.Blue) - kelvin) <= 1, "Kelvin estimate is not reversible.");
        }
        var original = JsonSerializer.Deserialize<DevelopSettings>("{\"Temperature\":35,\"WhiteBalance\":3}")!;
        var before = BasicDevelop.Apply(image, original).Data;
        _ = original.TemperatureKelvin;
        var restored = JsonSerializer.Deserialize<DevelopSettings>(JsonSerializer.Serialize(original))!;
        Check(BasicDevelop.Apply(image, restored).Data.SequenceEqual(before), "Reading Kelvin or saving migrated settings changed legacy development.");
        var settings = new DevelopSettings { TemperatureKelvin = 4200, Tint = 12 };
        restored = JsonSerializer.Deserialize<DevelopSettings>(JsonSerializer.Serialize(settings))!;
        Check(BasicDevelop.Apply(image, settings).Data.SequenceEqual(BasicDevelop.Apply(image, restored).Data), "Kelvin did not survive project/sync serialization.");
        foreach (double invalid in new[] { 1999d, 25001, double.NaN, double.PositiveInfinity })
        {
            bool rejected = false;
            try { new DevelopSettings { KelvinTemperature = invalid }.Validate(); }
            catch (ArgumentException) { rejected = true; }
            Check(rejected, "Invalid Kelvin temperature accepted.");
        }
    }

    public static void RawReview(string path, string output)
    {
        Directory.CreateDirectory(output);
        byte[] before;
        using (var stream = File.OpenRead(path)) { before = SHA256.HashData(stream); }
        var codec = new WpfImageCodec();
        var metadata = codec.ReadMetadata(path);
        var exif = PhotoExif.Read(path);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        var full = codec.DecodeLinear(path);
        Check(full.Width == metadata.Width && full.Height == metadata.Height, $"RAW metadata dimensions {metadata.Width}x{metadata.Height} disagree with decoded orientation {full.Width}x{full.Height}.");
        Check(full.Data.All(float.IsFinite), "RAW contains non-finite samples.");
        Check(full.Data.Take(300000).Distinct().Count() > 256, "RAW precision is limited to an 8-bit preview.");
        double scale = 1200d / Math.Max(full.Width, full.Height);
        var preview = full.Resample((int)Math.Round(full.Width * scale), (int)Math.Round(full.Height * scale));
        codec.Encode(preview.ToPixels(), Path.Combine(output, "decoded.png"));
        var reduced = codec.DecodeLinear(path, 1200);
        double fullMean = preview.Data.Average(v => (double)v), reducedMean = reduced.Data.Average(v => (double)v);
        Check(Math.Abs(reducedMean / fullMean - 1) < .03, "Preview and full RAW exposure differ by more than 3%.");
        Check(codec.DecodeLinear(path, 1200).Data.SequenceEqual(reduced.Data), "Cached RAW preview changed exposure.");
        var developed = BasicDevelop.Apply(preview, new() { Exposure = .6, Shadows = 25, Highlights = -30, Vibrance = 20 });
        codec.Encode(developed.ToPixels(), Path.Combine(output, "developed.png"));
        string export = Path.Combine(output, "developed.tiff");
        codec.EncodeLinear(developed, export);
        var roundtrip = codec.DecodeLinear(export);
        Check(roundtrip.Width == developed.Width && roundtrip.Height == developed.Height, "RAW TIFF roundtrip dimensions changed.");
        using (var stream = File.OpenRead(path)) { Check(SHA256.HashData(stream).SequenceEqual(before), "RAW original was modified."); }
        string report = $"RAW: {Path.GetExtension(path)}\nDimensions: {full.Width} x {full.Height}\nMetadata: {exif.Summary}\nSeconds including export: {clock.Elapsed.TotalSeconds:F2}\nSHA256 unchanged: {Convert.ToHexString(before)}\n";
        report += $"Linear mean: {fullMean:F6}; reduced: {reducedMean:F6}; peak: {full.Data.Max():F6}\n";
        File.WriteAllText(Path.Combine(output, "report.txt"), report);
        Console.WriteLine(report);
    }
}

