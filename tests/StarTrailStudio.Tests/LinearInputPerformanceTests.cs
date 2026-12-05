using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class LinearInputPerformanceTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Linear input performance: decoding preserves every 16-bit level and RGB order", Decode),
        ("Linear input performance: exposure preserves exact neutral, negative and HDR samples", Exposure)
    ];

    public static Task Decode()
    {
        string path = Path.Combine(Path.GetTempPath(), "linear-input-" + Guid.NewGuid().ToString("N") + ".tiff");
        try
        {
            foreach (var (width, height) in new[] { (17, 13), (1025, 257) })
            {
                var samples = new ushort[width * height * 3];
                for (int i = 0; i < samples.Length; i++) { samples[i] = (ushort)(i % 65536); }
                var bitmap = BitmapSource.Create(width, height, 96, 96, PixelFormats.Rgb48, null, samples, width * 6);
                var encoder = new TiffBitmapEncoder { Compression = TiffCompressOption.Zip };
                encoder.Frames.Add(BitmapFrame.Create(bitmap));
                using (var output = File.Create(path)) { encoder.Save(output); }
                var actual = new WpfImageCodec().DecodeLinear(path);
                Check(actual.Width == width && actual.Height == height, "Linear decoding changed image dimensions.");
                Check(actual.Data.Length == samples.Length, "Linear decoding changed the RGB sample count.");
                for (int i = 0; i < samples.Length; i++)
                {
                    Exact(actual.Data[i], LinearImage.ToLinear(samples[i] / 65535d), "Linear decoding", i);
                }
            }
            return Task.CompletedTask;
        }
        finally { File.Delete(path); }
    }

    public static Task Exposure()
    {
        foreach (var (width, height) in new[] { (1, 1), (17, 13), (1025, 257) })
        {
            var original = new float[width * height * 3];
            for (int i = 0; i < original.Length; i++) { original[i] = (float)((i * 7919L % 20003) / 13000d - .02); }
            original[0] = -0f;
            foreach (double stops in new[] { 0, -.75, .5, -12, 12 })
            {
                var image = new LinearImage(width, height, (float[])original.Clone());
                image.Expose(stops);
                float gain = (float)Math.Pow(2, stops);
                for (int i = 0; i < original.Length; i++)
                {
                    Exact(image.Data[i], original[i] * gain, "Exposure", i);
                }
            }
        }
        return Task.CompletedTask;
    }

    private static void Exact(float actual, float expected, string operation, int sample)
        => Check(BitConverter.SingleToInt32Bits(actual) == BitConverter.SingleToInt32Bits(expected), operation + " changed sample " + sample);

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
