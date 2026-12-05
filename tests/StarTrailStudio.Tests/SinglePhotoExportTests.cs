using System.IO;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestSinglePhotoExport(WpfImageCodec codec, string directory)
    {
        string original = Path.Combine(directory, "single-original.tiff");
        codec.EncodeLinear(SelectionLandscape(1, false), original);
        byte[] originalBytes = File.ReadAllBytes(original);
        var dialogs = new SinglePhotoDialogs();
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "single-recovery.stproj")), new ThemeService(), new LanguageService());
        Assert(!model.StackCommand.CanExecute(null) && !model.ExportCommand.CanExecute(null), "Empty project must disable export and stacking.");
        var photo = new FrameItemViewModel(new ImageFrame { FilePath = original });
        model.Frames.Add(photo);
        model.SelectedFrame = photo;
        WaitDevelopPreview(model);
        Assert(!model.StackCommand.CanExecute(null) && model.ExportCommand.CanExecute(null), "Single photograph must allow export without stacking.");
        var extra = new FrameItemViewModel(new ImageFrame { FilePath = original });
        model.Frames.Add(extra);
        Assert(model.StackCommand.CanExecute(null), "Two included photographs must enable stacking.");
        extra.IsIncluded = false;
        Assert(!model.StackCommand.CanExecute(null) && model.ExportCommand.CanExecute(null), "Only included photographs must count towards stacking.");
        model.Frames.Remove(extra);
        photo.Model.Development.Full.Exposure = .35;
        model.ActiveLightPollution.Enabled = true;
        model.ActiveLightPollution.Strength = 60;
        model.ActiveLightPollution.SkyExposure = .3;
        model.ActiveLightPollution.Mask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)], Feather = .03 };
        model.CumulativeEnabled = true;
        model.CumulativeDirectory = "";
        model.FillGaps = true;
        model.CometEnabled = true;
        var trailsMask = CopyForPollutionTest(model.ActiveLightPollution.Mask);
        foreach (var (format, extension) in new[] { (ImageExportFormat.Tiff, "tiff"), (ImageExportFormat.Png, "png"), (ImageExportFormat.Jpeg, "jpg") })
        {
            // A single frame also exports an image in the video module, using its own correction.
            model.IsTimelapse = format == ImageExportFormat.Png;
            if (model.IsTimelapse)
            {
                model.ActiveLightPollution.Enabled = true;
                model.ActiveLightPollution.Strength = 30;
                model.ActiveLightPollution.SkyExposure = .7;
                model.ActiveLightPollution.Mask = CopyForPollutionTest(trailsMask);
            }
            model.StudioChanged("ActiveLightPollution.Enabled");
            var settings = model.ActiveLightPollution;
            var expected = RegionalDevelop.Apply(codec.DecodeLinear(original), photo.Model.Development, model.Sky);
            var reference = RegionalDevelop.Apply(codec.DecodeLinear(original, 1200), photo.Model.Development, model.Sky);
            new LightPollutionCorrection(reference, settings).Apply(expected);
            string output = Path.Combine(directory, "single-export." + extension);
            dialogs.Options = new ExportOptions(output, format, 100);
            RunSingleExport(model, dialogs, () => File.Exists(output));
            Assert(dialogs.Error.Length == 0 && !model.IsBusy, "Single export failed: " + dialogs.Error);
            AssertSingleExportImage(codec, output, expected, format);
            Assert(ReferenceEquals(model.SelectedFrame, photo) && !model.DisplayFrames.Any(f => f.IsFinalImage), "Single export replaced the editable photograph with a stack.");
            Assert(File.ReadAllBytes(original).SequenceEqual(originalBytes), "Single export changed the original photograph.");
            Assert(dialogs.FolderRequests == 0, "Single export requested sequence output folders.");
        }
        dialogs.Options = new ExportOptions(original, ImageExportFormat.Tiff, 100);
        RunSingleExport(model, dialogs, () => dialogs.Error.Length > 0);
        Assert(dialogs.Error.Length > 0 && File.ReadAllBytes(original).SequenceEqual(originalBytes), "Single export must reject overwriting an original.");
    }

    private static void AssertSingleExportImage(WpfImageCodec codec, string output, LinearImage expected, ImageExportFormat format)
    {
        var result = codec.DecodeLinear(output);
        Assert(result.Width == expected.Width && result.Height == expected.Height, "Single export changed native dimensions.");
        if (format == ImageExportFormat.Tiff)
        {
            Assert(result.Data.Zip(expected.Data).All(p => Math.Abs(p.First - p.Second) < .0001), "TIFF did not preserve developed linear samples.");
            using var stream = File.OpenRead(output);
            var bitmap = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            Assert(bitmap.Format.BitsPerPixel == 48, "Single TIFF export must preserve 16 bits per channel.");
        }
        else
        {
            var pixels = codec.Decode(output).Pixels;
            var expectedPixels = expected.ToPixels().Pixels;
            double error = pixels.Zip(expectedPixels).Average(p => Math.Abs(p.First - p.Second));
            Assert(error <= (format == ImageExportFormat.Png ? .01 : 3), "Single export differs from the selected processing settings.");
        }
    }

    private static void RunSingleExport(MainWindowViewModel model, SinglePhotoDialogs dialogs, Func<bool> completed)
    {
        dialogs.Error = "";
        model.ExportCommand.Execute(null);
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        timer.Tick += (_, _) => { if ((!model.IsBusy && (completed() || dialogs.Error.Length > 0)) || elapsed.Elapsed > TimeSpan.FromSeconds(15)) { frame.Continue = false; } };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Assert(elapsed.Elapsed < TimeSpan.FromSeconds(15), "Single photograph export timed out.");
    }

    private sealed class SinglePhotoDialogs : IDialogService
    {
        public ExportOptions? Options { get; set; }
        public string Error { get; set; } = "";
        public int FolderRequests { get; private set; }
        public string[] SelectImages() => [];
        public string? SelectFolder() { FolderRequests++; return null; }
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => null;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => Options;
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => Error = message;
    }
}
