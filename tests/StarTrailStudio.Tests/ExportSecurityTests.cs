using System.IO;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class ExportSecurityTests
{
    public static Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-export-security-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            var image = new LinearImage(8, 6);
            Array.Fill(image.Data, .25f);
            string source = Path.Combine(directory, "source.tif");
            codec.EncodeLinear(image, source);
            VerifySequence(codec, source, directory);
            VerifyCumulative(codec, image, directory);
            VerifyRejectedFormat(codec, source, directory);
            VerifyFailedImageWrite(codec, image, directory);
        }
        finally { Directory.Delete(directory, true); }
        return Task.CompletedTask;
    }

    private static TimelapseExportService Export(IImageCodec codec, string source, string output, string kind) =>
        new(codec, new([source], null, new ProjectDocument { Timelapse = new() { Height = 0 } }, [0], kind, output),
            new SilentProgress(), CancellationToken.None);

    private static void VerifySequence(WpfImageCodec codec, string source, string directory)
    {
        string output = Path.Combine(directory, "sequence");
        Directory.CreateDirectory(output);
        string existing = Path.Combine(output, ".000000.partial.png");
        File.WriteAllText(existing, "must survive");
        Export(codec, source, output, "png").Run();
        Check(File.ReadAllText(existing) == "must survive", "Sequence export overwrote or deleted an unrelated file.");
        Check(codec.Decode(Path.Combine(output, "000000.png")).Width == 8, "Sequence output is invalid.");
        var failingCodec = new FailingCodec(codec);
        string failedOutput = Path.Combine(directory, "failed-sequence");
        try { Export(failingCodec, source, failedOutput, "png").Run(); }
        catch (IOException) { Check(Directory.GetFiles(failedOutput).Length == 0, "Failed sequence left partial output."); return; }
        throw new InvalidOperationException("Injected export failure was ignored.");
    }

    private static void VerifyCumulative(WpfImageCodec codec, LinearImage image, string directory)
    {
        var output = new CumulativeOutput(codec, new CumulativeOptions(directory));
        string existing = Path.Combine(output.DirectoryPath, "000001.partial.png");
        File.WriteAllText(existing, "must survive");
        output.Save(image.ToPixels(), 1, CancellationToken.None);
        Check(File.ReadAllText(existing) == "must survive", "Cumulative export deleted an unrelated file.");
        Check(codec.Decode(Path.Combine(output.DirectoryPath, "000001.png")).Pixels.SequenceEqual(image.ToPixels().Pixels), "Cumulative pixels changed.");
    }

    private static void VerifyRejectedFormat(WpfImageCodec codec, string source, string directory)
    {
        foreach (string kind in new[] { "../outside.png", "png/../../outside", "unsupported" })
        {
            string output = Path.Combine(directory, "invalid-format");
            try { Export(codec, source, output, kind).Run(); }
            catch (ArgumentException) { Check(!Directory.Exists(output), "Invalid export format created output."); continue; }
            throw new InvalidOperationException("Invalid export format was accepted.");
        }
    }

    private static void VerifyFailedImageWrite(WpfImageCodec codec, LinearImage image, string directory)
    {
        string destination = Path.Combine(directory, "image.jpg");
        File.WriteAllText(destination, "existing image");
        // JPEG cannot represent a dimension of 65536. WIC rejects it during Save.
        var oversized = new PixelBuffer(65536, 1, new byte[65536 * 4]);
        bool rejected = false;
        try { codec.Encode(oversized, destination); }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or IOException or System.Runtime.InteropServices.COMException)
        {
            rejected = true;
        }
        Check(rejected && File.ReadAllText(destination) == "existing image", "Failed encoding damaged the previous image.");
        codec.EncodeLinear(image, destination);
        Check(codec.Decode(destination).Width == image.Width, "Atomic replacement did not save a valid image.");
        byte[] before = File.ReadAllBytes(destination);
        using (var locked = new FileStream(destination, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            try { codec.EncodeLinear(image, destination); throw new InvalidOperationException("Locked destination was replaced."); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Check(File.ReadAllBytes(destination).SequenceEqual(before), "Failed image export changed its destination.");
            }
        }
        Check(!Directory.GetFiles(directory, "*.tmp").Any(), "Image export left temporary files.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }

    private sealed class SilentProgress : IProgress<TimelapseProgress>
    {
        public void Report(TimelapseProgress value) { /* Progress is irrelevant to these filesystem checks. */ }
    }

    private sealed class FailingCodec(IImageCodec inner) : IImageCodec
    {
        public ImageMetadata ReadMetadata(string path) => inner.ReadMetadata(path);
        public PixelBuffer Decode(string path, int? maxDimension = null) => inner.Decode(path, maxDimension);
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => inner.DecodePreview(path, maximum);
        public LinearImage DecodeLinear(string path, int? maximum = null) => inner.DecodeLinear(path, maximum);
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => inner.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => inner.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90)
        {
            File.WriteAllText(path, "partial frame");
            throw new IOException("Injected write failure.");
        }
    }
}
