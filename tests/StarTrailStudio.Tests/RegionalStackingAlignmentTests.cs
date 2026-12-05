using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task CheckRegionalReferenceAlignmentAsync(string directory)
    {
        var codec = new WpfImageCodec();
        var model = new MainWindowViewModel(codec, new RegionalDialogs(directory), new ProjectSessionService(Path.Combine(directory, "alignment-recovery.stproj")), new ThemeService(), new LanguageService());
        var source = new PixelBuffer(256, 160, new byte[256 * 160 * 4]);
        for (int p = 0; p < 256 * 160; p++)
        {
            uint hash = unchecked((uint)p * 747796405u + 2891336453u);
            byte value = (byte)(30 + (hash ^ (hash >> 16)) % 150);
            for (int c = 0; c < 3; c++) { source.Pixels[p * 4 + c] = value; }
            source.Pixels[p * 4 + 3] = 255;
        }
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, "aligned-reference-" + i + ".png");
            codec.Encode(i == 2 ? FrameAlignment.Translate(source, new FrameShift(-3, 2)) : source, path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, IsIncluded = i < 2, PixelWidth = 256, PixelHeight = 160 }));
        }
        model.SelectedFrame = model.Frames[2];
        model.SkyMethod = GroundStackingMethod.SingleFrame;
        model.GroundMethod = GroundStackingMethod.SingleFrame;
        model.AlignFrames = true;
        model.CropToCommonArea = true;
        await RunVersionCommandAsync(model.StackCommand);
        var version = model.SelectedFrame.StackVersion ?? throw new InvalidOperationException("Aligned reference did not produce a completed version.");
        var original = codec.DecodeLinear(model.Frames[0].FilePath);
        var expected = new LinearImage(253, 158);
        for (int y = 0; y < expected.Height; y++) { Array.Copy(original.Data, ((y + 2) * 256) * 3, expected.Data, y * 253 * 3, 253 * 3); }
        RegionalStackingTests.Near(new LinearImage(version.Width, version.Height, version.Pixels), expected, "Excluded reference alignment and common crop");
        Console.WriteLine("PASS: excluded reference is aligned to the original sequence; the common crop retains known pixel positions and native precision.");
    }
}
