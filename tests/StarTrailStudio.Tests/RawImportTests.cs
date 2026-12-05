using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;

namespace StarTrailStudio.Tests;

internal static class RawImportTests
{
    public static Task Run()
    {
        string[] rawExtensions = [".nef", ".raf", ".arw", ".srf", ".sr2", ".crw", ".cr2", ".cr3"];
        string[] rasterExtensions = [".jpg", ".jpeg", ".png", ".tif", ".tiff"];
        var filters = ImageSelectionDialog.GetFilters();
        var allPatterns = filters[0].Pattern.Split(';').ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (string extension in rawExtensions.Concat(rasterExtensions))
        {
            foreach (string variant in new[] { extension, extension.ToUpperInvariant() })
            {
                string path = "photo" + variant;
                Check(ImageSelectionDialog.IsImage(path), "Picker rejected " + variant);
                Check(RawImageCodec.Supports(path) == rawExtensions.Contains(extension), "Incorrect codec selected for " + variant);
                Check(allPatterns.Contains("*" + variant), "All-images filter omitted " + variant);
            }
        }
        Check(filters.Any(filter => filter.Pattern == "*.arw;*.srf;*.sr2"), "Sony filter is missing.");
        Check(filters.Any(filter => filter.Pattern == "*.crw;*.cr2;*.cr3"), "Canon filter is missing.");
        foreach (string path in new[] { "photo.arw.jpg", "photo.cr3.tmp", "photo", "photo.heic" })
        {
            Check(!RawImageCodec.Supports(path), "Non-RAW input routed to LibRaw: " + path);
        }
        Check(!ImageSelectionDialog.IsImage("photo.cr3.tmp"), "Picker accepted a temporary file.");

        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.RawImportTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string nested = Path.Combine(directory, "nested");
            Directory.CreateDirectory(nested);
            string[] files = rawExtensions.Concat(rasterExtensions).Select((extension, index) =>
                Path.Combine(index % 2 == 0 ? directory : nested, index + extension.ToUpperInvariant())).ToArray();
            foreach (string file in files) { File.WriteAllBytes(file, [0]); }
            File.WriteAllBytes(Path.Combine(nested, "ignored.cr3.tmp"), [0]);
            var expected = files.ToHashSet(StringComparer.OrdinalIgnoreCase);
            Check(MainWindowViewModel.ExpandPaths(files).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(expected),
                "Direct file import dropped supported formats.");
            Check(MainWindowViewModel.ExpandPaths([directory]).ToHashSet(StringComparer.OrdinalIgnoreCase).SetEquals(expected),
                "Recursive folder import dropped supported formats or accepted unrelated files.");

            // Invalid RAW data must reach LibRaw through every public read path,
            // rather than falling back to a WIC preview or requiring an OS codec.
            var codec = new WpfImageCodec();
            foreach (string file in files.Where(RawImageCodec.Supports))
            {
                Action[] readers =
                [
                    () => { codec.ReadMetadata(file); },
                    () => { codec.DecodeLinear(file); },
                    () => { codec.Decode(file); },
                    () => { codec.DecodePreview(file); },
                    () => { PhotoExif.Read(file); }
                ];
                foreach (var read in readers) { VerifyRawRead(read, file); }
            }
        }
        finally { Directory.Delete(directory, true); }
        return RawDecodingTests.Run();
    }

    private static void VerifyRawRead(Action read, string file)
    {
        bool rejectedByRaw = false;
        try { read(); }
        catch (InvalidDataException error)
        {
            rejectedByRaw = error.Message.StartsWith("Cannot decode RAW", StringComparison.Ordinal);
        }
        Check(rejectedByRaw, "Public image read did not reject invalid input through LibRaw: " + file);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
