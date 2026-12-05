using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static async Task CheckAutomaticRegionalMaskAsync(string directory)
    {
        string work = Path.Combine(directory, "automatic-mask");
        Directory.CreateDirectory(work);
        var codec = new WpfImageCodec();
        var dialogs = new RegionalDialogs(work);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(work, "recovery.stproj")), new ThemeService(), new LanguageService());
        AddAutomaticMaskFixture(model, codec, work);
        model.SelectedFrame = model.Frames[0];
        model.SkyMethod = GroundStackingMethod.Darken;
        model.GroundMethod = GroundStackingMethod.Lighten;
        await CheckInlineStackingMaskAsync(model);
        await RunVersionCommandAsync(model.ExportCommand);
        Assert(model.Sky.IsDefined && dialogs.Error.Length == 0, "Direct export did not detect the sky automatically: " + dialogs.Error);
        var mask = SkyMaskRasterizer.Rasterize(model.Sky, 192, 128);
        Assert(mask[20 * 192 + 96] > .99f && mask[110 * 192 + 96] < .001f, "Automatic mask missed the known sky/ground boundary.");
        var expected = codec.DecodeLinear(model.Frames[0].FilePath);
        var ground = codec.DecodeLinear(model.Frames[1].FilePath);
        for (int p = 0; p < mask.Length; p++)
        {
            for (int c = 0; c < 3; c++) { int k = p * 3 + c; expected.Data[k] = expected.Data[k] * mask[p] + ground.Data[k] * (1 - mask[p]); }
        }
        CheckLinearTrailsSamples(codec.DecodeLinear(dialogs.Output), expected, "Automatic sky/ground direct export");
        model.Sky.Polygon.Clear();
        model.StudioChanged();
        await RunVersionCommandAsync(model.StackCommand);
        var version = model.SelectedFrame.StackVersion!;
        RegionalStackingTests.Near(new LinearImage(version.Width, version.Height, version.Pixels), expected, "Automatic sky/ground stack");
        string savedMask = JsonSerializer.Serialize(model.Sky);
        Assert(JsonSerializer.Serialize(version.Mask) == savedMask, "The version lost its automatic mask.");
        await RunVersionCommandAsync(model.SaveProjectCommand);
        var stored = await new ProjectDocumentStore().LoadAsync(dialogs.Project);
        Assert(JsonSerializer.Serialize(stored.Sky) == savedMask, "The project lost its automatic mask.");
        model.Sky.Polygon = [new(0, 0), new(1, 0), new(1, .3), new(0, .3)];
        model.StudioChanged();
        string editedMask = JsonSerializer.Serialize(model.Sky);
        await RunVersionCommandAsync(model.StackCommand);
        Assert(JsonSerializer.Serialize(model.Sky) == editedMask, "Stacking replaced an edited mask.");
        Console.WriteLine("PASS: automatic mask separates known sky/ground, composes numeric output, persists in project/version and preserves manual edits.");
    }
    private static void AddAutomaticMaskFixture(MainWindowViewModel model, WpfImageCodec codec, string work)
    {
        for (int f = 0; f < 2; f++)
        {
            var image = new LinearImage(192, 128);
            for (int y = 0; y < image.Height; y++)
            {
                for (int x = 0; x < image.Width; x++)
                {
                    int p = (y * image.Width + x) * 3;
                    float level = (y < 80 ? .12f : .008f) * (f + 1);
                    image.Data[p] = level; image.Data[p + 1] = level; image.Data[p + 2] = level * (y < 80 ? 1.5f : .7f);
                }
            }
            string path = Path.Combine(work, $"photo-{f}.tiff");
            codec.EncodeLinear(image, path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, IsIncluded = true, PixelWidth = image.Width, PixelHeight = image.Height }));
        }
    }

}
