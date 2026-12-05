using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using StarTrailStudio.App.Controls;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestLightPollutionSelectionInViewer(WpfImageCodec codec, string directory)
    {
        var dialogs = new StackPreviewDialogs();
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "pollution-recovery.stproj")), new ThemeService(), new LanguageService());
        string path = Path.Combine(directory, "pollution.tiff");
        codec.EncodeLinear(SelectionLandscape(1, true), path);
        model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path }));
        var window = new MainWindow { DataContext = model, Width = 1600, Height = 1000 };
        Application.Current.MainWindow = window;
        try
        {
            window.Show();
            model.SelectedFrame = model.Frames[0];
            WaitDevelopPreview(model);
            VerifyPollutionDraft(model, window, false);
            VerifyPollutionDraft(model, window, true);
            PumpSelectionTask(model.ReviewLightPollutionAsync(true, false));
            model.IsTimelapse = false;
            Assert(model.EditingDevelopMask is null, "Changing modules retained a pollution draft.");
            TestLightPollutionLivePreview(model, window, codec);
            model.EnglishCommand.Execute(null);
            Assert(Descendants(window).OfType<System.Windows.Controls.Primitives.ToggleButton>().Where(t => AutomationProperties.GetAutomationId(t) is "CopyDevelopRegion" or "SyncPhotoPollution" or "SyncVideoPollution").All(t => AutomationProperties.GetName(t) == "Sync settings with checked photos"), "Synchronization icons did not localize their accessible names.");
            model.SpanishCommand.Execute(null);
            Assert(dialogs.Error.Length == 0, "Pollution editor reported an error: " + dialogs.Error);
        }
        finally { window.Close(); }
    }

    private static void VerifyPollutionDraft(MainWindowViewModel model, Window window, bool video)
    {
        model.IsTimelapse = video;
        model.SelectDevelopTarget(DevelopTarget.Ground);
        PumpSelectionTask(model.BeginDevelopSelectionAsync());
        var settings = model.ActiveLightPollution;
        PumpSelectionTask(model.ReviewLightPollutionAsync(video, false));
        Assert(model.IsEditingLightPollutionMask && model.EditingDevelopMask is { IsDefined: true }, "Pollution mask was not editable in the viewer.");
        var viewer = (StarTrailStudio.App.Controls.ImageViewport)((MainWindow)window).FindName("PhotoViewport");
        Assert(!viewer.CanUndoMaskSelection, "Pollution editor inherited another mask's undo history.");
        var tools = Descendants(window).OfType<WrapPanel>().Single(p => AutomationProperties.GetAutomationId(p) == "DevelopSelectionTools");
        Assert(tools.Visibility == Visibility.Visible && !Descendants(tools).OfType<CheckBox>().Any(), "Pollution editor showed photo development scope or hid its toolbar.");
        model.EditingDevelopMask!.Strokes.Add(new([new(.5, .2)], .02, true));
        PumpSelectionTask(model.AcceptDevelopSelectionAsync());
        Assert(!model.IsEditingLightPollutionMask && settings.Mask.Strokes.Count == 1, "Approval did not save the pollution mask.");
        Assert(model.Frames[0].Model.DevelopMask is null && !model.Sky.IsDefined, "Pollution edits changed development or stacking masks.");
        PumpSelectionTask(model.ReviewLightPollutionAsync(video, false));
        Assert(!ReferenceEquals(settings.Mask, model.EditingDevelopMask), "Pollution draft shares the saved mask.");
        model.EditingDevelopMask.Strokes.Clear();
        model.DiscardDevelopSelection();
        Assert(settings.Mask.Strokes.Count == 1 && model.EditingDevelopMask is null, "Discard altered the saved pollution mask.");
        PumpSelectionTask(model.ReviewLightPollutionAsync(video, true));
        Assert(model.EditingDevelopMask!.Strokes.Count == 0 && settings.Mask.Strokes.Count == 1, "Detection overwrote the saved mask before approval.");
        model.DiscardDevelopSelection();
    }
    private static void TestLightPollutionLivePreview(MainWindowViewModel model, MainWindow window, WpfImageCodec codec)
    {
        model.SelectDevelopTarget(DevelopTarget.Full);
        model.IsTimelapse = false;
        var settings = model.ActiveLightPollution;
        settings.Mask = new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, .3), new(0, .3)], Feather = .02 };
        PumpSelectionTask(model.RefreshLightPollutionPreviewAsync());
        SetPollutionEnabled(model, window, "ActiveLightPollution.Enabled", true);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Enable");
        SetPollutionRange(model, window, "ActiveLightPollution.Strength", 80);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Strength");
        SetPollutionRange(model, window, "ActiveLightPollution.SkyExposure", 1);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Sky exposure");
        SetPollutionRange(model, window, "ActiveLightPollution.Mask.Feather", .1);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Feather");
        PumpSelectionTask(model.ReviewLightPollutionAsync(false, false));
        model.EditingDevelopMask!.Strokes.Add(new([new(.5, .2)], .04, true));
        ChangePollutionPreview(model, () => PumpSelectionTask(model.AcceptDevelopSelectionAsync()));
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Approved mask");
        ChangePollutionPreview(model, () => { model.Develop.Exposure = .4; model.StudioChanged("Develop.Exposure"); });
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Basic development composition");
        ChangePollutionPreview(model, () => model.IsActualSize = true);
        SetPollutionRange(model, window, "ActiveLightPollution.Strength", 25);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Native preview cache invalidation");
        string secondPath = Path.Combine(Path.GetDirectoryName(model.Frames[0].FilePath)!, "pollution-second.tiff");
        codec.EncodeLinear(SelectionLandscape(1.4, true), secondPath);
        var second = new FrameItemViewModel(new ImageFrame { FilePath = secondPath });
        model.Frames.Add(second);
        ChangePollutionPreview(model, () => model.SelectedFrame = second);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Independent settings on another photo");
        ChangePollutionPreview(model, () => model.SelectedFrame = model.Frames[0]);
        SetPollutionEnabled(model, window, "ActiveLightPollution.Enabled", false);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Disable restores source");
        ChangePollutionPreview(model, () => model.IsTimelapse = true);
        var video = model.ActiveLightPollution;
        video.Mask = CopyForPollutionTest(settings.Mask);
        SetPollutionEnabled(model, window, "ActiveLightPollution.Enabled", true);
        SetPollutionRange(model, window, "ActiveLightPollution.Strength", 90);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Timelapse settings");
        ChangePollutionPreview(model, () => model.IsTimelapse = false);
        AssertPollutionPreview(model, ExpectedPollutionPhoto(model, codec), "Module settings remain independent");
        model.IsActualSize = false;
        var stacked = model.GetStackResultAsync(model.Frames.Select(f => f.FilePath).ToArray(), null, new InlineProgress<StackProgress>(_ => { }), CancellationToken.None).GetAwaiter().GetResult();
        model.SetFinalImage(stacked);
        PumpSelectionTask(model.RefreshDevelopPreviewAsync());
        AssertPollutionPreview(model, ExpectedPollutionStack(model, codec), "Stack uses per-photo settings");
        Assert(!model.CanEditPhotoSettings, "Stack must require selecting a source photo for pollution edits.");
    }

    private static SkyMask CopyForPollutionTest(SkyMask mask) => new() { Polygon = mask.Polygon.ToList(), Feather = mask.Feather };

    private static PixelBuffer ExpectedPollutionPhoto(MainWindowViewModel model, WpfImageCodec codec)
    {
        var selected = model.SelectedFrame!;
        var source = RegionalDevelop.Apply(codec.DecodeLinear(selected.FilePath), selected.Model.Development, model.Sky);
        var settings = model.ActiveLightPollution;
        if (!settings.Enabled && selected.Model.Development.IsNeutral) { return codec.Decode(selected.FilePath); }
        if (settings.Enabled)
        {
            var first = selected;
            var reference = RegionalDevelop.Apply(codec.DecodeLinear(first.FilePath, 1200), first.Model.Development, model.Sky);
            new LightPollutionCorrection(reference, settings).Apply(source);
        }
        return source.ToPixels();
    }

    private static PixelBuffer ExpectedPollutionStack(MainWindowViewModel model, WpfImageCodec codec)
    {
        var frames = model.Frames.Where(f => f.IsIncluded).ToArray();
        var pipeline = new FramePipeline(codec, frames.Select(f => f.FilePath).ToArray(), null, new(false, 1600, 30), CancellationToken.None);
        pipeline.DevelopFrame = (i, image) => RegionalDevelop.Apply(image, frames[i].Model.Development, model.Sky);
        var renderer = new SequenceRenderer(pipeline, model.Advanced, model.Sky, CancellationToken.None, frames.Select(f => f.Model.LightPollution).ToArray());
        var settings = new TimelapseSettings { Mode = TimelapseMode.Accumulative, Height = 0 };
        int[] indices = settings.Select(frames.Length);
        return RegionalDevelop.Apply(renderer.Render(indices, indices.Length - 1, settings, true), model.ActiveDevelopment, model.Sky).ToPixels();
    }

    private static void AssertPollutionPreview(MainWindowViewModel model, PixelBuffer expected, string scenario)
    {
        var image = model.PreviewImage!;
        var pixels = new byte[image.PixelWidth * image.PixelHeight * 4];
        image.CopyPixels(pixels, image.PixelWidth * 4, 0);
        Assert(image.PixelWidth == expected.Width && image.PixelHeight == expected.Height && pixels.SequenceEqual(expected.Pixels), scenario + " preview differs from linear processing.");
    }

    private static void SetPollutionEnabled(MainWindowViewModel model, Window window, string path, bool value)
    {
        foreach (var section in Descendants(window).OfType<Expander>().Where(e => e.Tag?.ToString() is "light-pollution" or "video-exposure")) { section.IsExpanded = true; }
        window.UpdateLayout();
        var check = Descendants(Descendants(window).OfType<StudioControls>().Single(c => c.Video == model.IsTimelapse)).OfType<CheckBox>().Single(c => BindingOperations.GetBinding(c, System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty)?.Path.Path == path);
        ChangePollutionPreview(model, () => check.IsChecked = value);
    }

    private static void SetPollutionRange(MainWindowViewModel model, Window window, string path, double value)
    {
        foreach (var section in Descendants(window).OfType<Expander>().Where(e => e.Tag?.ToString() is "light-pollution" or "video-exposure")) { section.IsExpanded = true; }
        window.UpdateLayout();
        var slider = Descendants(Descendants(window).OfType<StudioControls>().Single(c => c.Video == model.IsTimelapse)).OfType<NumericSlider>().Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == path);
        ChangePollutionPreview(model, () => Descendants(slider).OfType<Slider>().Single().Value = value);
    }

    private static void ChangePollutionPreview(MainWindowViewModel model, Action change)
    {
        var before = model.PreviewImage;
        change();
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        timer.Tick += (_, _) => { if (!ReferenceEquals(before, model.PreviewImage) || elapsed.Elapsed > TimeSpan.FromSeconds(10)) { frame.Continue = false; } };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Assert(!ReferenceEquals(before, model.PreviewImage), "Pollution controls did not automatically refresh the main viewer: " + model.StatusText);
    }

}

