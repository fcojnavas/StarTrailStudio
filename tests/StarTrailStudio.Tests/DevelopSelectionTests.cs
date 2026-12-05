using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunDevelopSelectionTestsAsync(bool regionalSyncOnly = false)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-selection-" + Guid.NewGuid().ToString("N"));
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                Directory.CreateDirectory(directory);
                var codec = new WpfImageCodec();
                TestRegionalPhotoSettingsSync(codec, directory);
                if (regionalSyncOnly) { app.Shutdown(); completion.SetResult(); return; }
                AutomaticSelectionExposure();
                SkyMaskBoundaryTests.Run();
                TestPhotoDevelopSync(codec);
                TestAutomaticPhotoSettingsSync(codec, directory);
                TestSelectionInViewer(codec, directory);
                TestLightPollutionSelectionInViewer(codec, directory);
                TestSinglePhotoExport(codec, directory);
                WriteSelectionFixture(codec);
                app.Shutdown();
                completion.SetResult();
            }
            catch (Exception ex) { completion.SetException(ex); }
            finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static LinearImage SelectionLandscape(double gain, bool stars, double horizon = .6)
    {
        var image = new LinearImage(320, 200);
        for (int y = 0; y < image.Height; y++)
        {
            for (int x = 0; x < image.Width; x++)
            {
                double boundary = horizon + .07 * Math.Sin(x / 45d);
                float value = (float)(gain * (y / (double)image.Height < boundary ? .1 : .01));
                int offset = (y * image.Width + x) * 3;
                image.Data[offset] = image.Data[offset + 1] = image.Data[offset + 2] = value;
                if (stars && y < 60 && (x * 31 + y * 17) % 1009 == 0)
                {
                    image.Data[offset] = image.Data[offset + 1] = image.Data[offset + 2] = (float)gain;
                }
            }
        }
        return image;
    }

    private static void AutomaticSelectionExposure()
    {
        float[]? reference = null;
        foreach (double gain in new[] { 1d, .001, .000001 })
        {
            foreach (bool stars in new[] { false, true })
            {
                var image = SelectionLandscape(gain, stars);
                var original = image.Data.ToArray();
                var coverage = SkyMaskRasterizer.Rasterize(AutomaticSkyMask.Detect(image), image.Width, image.Height);
                Assert(coverage[40 * image.Width + 160] > .99 && coverage[175 * image.Width + 160] < .001, "Detection missed a dark, neutral skyline with or without stars.");
                Assert(image.Data.SequenceEqual(original), "Detection modified original samples.");
                reference ??= coverage;
                Assert(coverage.Zip(reference).All(p => Math.Abs(p.First - p.Second) < .00001), "Sky detection depends on exposure or isolated stars.");
                for (int x = 0; x < image.Width; x += 20)
                {
                    int boundary = (int)((.6 + .07 * Math.Sin(x / 45d)) * image.Height);
                    Assert(coverage[(boundary - 14) * image.Width + x] > .99 && coverage[(boundary + 8) * image.Width + x] < .001, "Detection did not follow an uneven horizon.");
                }
            }
        }
    }

    private static void TestSelectionInViewer(WpfImageCodec codec, string directory)
    {
        var dialogs = new StackPreviewDialogs();
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, i + ".tiff");
            codec.EncodeLinear(SelectionLandscape(1, i == 0, .4 + i * .15), path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 320, PixelHeight = 200 }));
        }
        var window = new MainWindow { DataContext = model, Width = 1600, Height = 1000 };
        Application.Current.MainWindow = window;
        try
        {
            window.Show();
            model.SelectedFrame = model.Frames[0];
            WaitDevelopPreview(model);
            model.SelectDevelopTarget(DevelopTarget.Sky);
            PumpSelectionTask(model.BeginDevelopSelectionAsync());
            Assert(model.EditingDevelopMask is { IsDefined: true }, "Sky did not propose a selection.");
            Assert(model.Frames.All(f => f.Model.DevelopMask is null), "A proposal committed before approval.");
            var mask = model.EditingDevelopMask!;
            mask.Strokes.Add(new([new(.5, .8)], .04, false));
            PumpSelectionTask(model.AcceptDevelopSelectionAsync());
            Assert(model.Frames[0].Model.DevelopMask?.Strokes.Count == 1 && model.Frames[1].Model.DevelopMask is null, "Single-photo approval affected another photo.");
            model.SelectDevelopTarget(DevelopTarget.Ground);
            Assert(model.EditingDevelopMask?.Strokes.Count == 1, "Ground did not restore the complementary saved selection.");
            Assert(!ReferenceEquals(model.EditingDevelopMask, model.Frames[0].Model.DevelopMask), "Draft selection shares approved mutable state.");
            model.EditingDevelopMask!.Strokes.Clear();
            model.DiscardDevelopSelection();
            Assert(model.Frames[0].Model.DevelopMask?.Strokes.Count == 1, "Discard lost approved edits.");
            TestSwitchPhotoDraft(model);
            TestCopySelection(model);
            TestPerPhotoSelection(model);
            model.SelectDevelopTarget(DevelopTarget.Sky);
            model.SelectDevelopTarget(DevelopTarget.Full);
            Assert(model.EditingDevelopMask is null && model.CanAdjustDevelop, "Whole image retained selection editing.");
            var viewer = (ImageViewport)window.FindName("PhotoViewport");
            viewer.UpdateLayout();
            var tools = Descendants(window).OfType<WrapPanel>().Single(p => AutomationProperties.GetAutomationId(p) == "DevelopSelectionTools");
            Assert(tools.Visibility == Visibility.Collapsed, "Whole image retained the selection toolbar.");
            VerifyStableSelectionViewport(viewer, model);
            VerifySelectionHeader(window, viewer, tools, model);
            var mode = Descendants(tools).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "DevelopSelectionTool");
            mode.SelectedIndex = 0;
            Assert(((Image)((ScrollViewer)viewer.Children[0]).Content).Cursor == System.Windows.Input.Cursors.Cross, "Polygon editing hides the cursor.");
            Assert(!Descendants(tools).OfType<Slider>().Single(s => AutomationProperties.GetAutomationId(s) == "DevelopBrushRadius").IsEnabled, "Polygon tool retained brush controls.");
            VerifyBrushRadiusModes(tools, mode);
            mode.SelectedIndex = 2;
            model.EnglishCommand.Execute(null);
            Assert(Descendants(tools).OfType<Button>().Any(b => AutomationProperties.GetName(b) == "Apply selection"), "Selection toolbar did not localize to English.");
            Assert(mode.SelectedIndex == 2, "Language change reset the active selection tool.");
            CaptureSelectionToolbar(tools, "en");
            model.SpanishCommand.Execute(null);
            CaptureSelectionToolbar(tools, "es");
            model.SelectDevelopTarget(DevelopTarget.Full);
            model.SelectedFrame = null;
            WaitDevelopPreview(model);
            Assert(dialogs.Error.Length == 0, "Selection workflow reported an error: " + dialogs.Error);
        }
        finally { window.Close(); }
    }

    private static void VerifyBrushRadiusModes(WrapPanel tools, ComboBox mode)
    {
        var slider = Descendants(tools).OfType<Slider>().Single(s => AutomationProperties.GetAutomationId(s) == "DevelopBrushRadius");
        var row = (Panel)slider.Parent;
        var number = row.Children.OfType<TextBox>().Single();
        var peer = new System.Windows.Automation.Peers.SliderAutomationPeer(slider);
        var provider = (System.Windows.Automation.Provider.IRangeValueProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.RangeValue);
        foreach (int index in new[] { 1, 2, 0, 1 })
        {
            mode.SelectedIndex = index;
            Assert(slider.IsEnabled == (index != 0) && number.IsEnabled == (index != 0), "Brush radius remained blocked after switching tools.");
            if (index == 0) { continue; }
            double radius = .01 * (index + 1);
            provider.SetValue(radius);
            Assert(Math.Abs(slider.Value - radius) < .00001, "Brush radius ignored an accessible adjustment.");
        }
    }
    private static void VerifyStableSelectionViewport(ImageViewport viewer, MainWindowViewModel model)
    {
        viewer.FitToWindow();
        viewer.UpdateLayout();
        var image = (Image)((ScrollViewer)viewer.Children[0]).Content;
        var position = image.TranslatePoint(new Point(), viewer);
        var size = image.RenderSize;
        Assert(viewer.ActualWidth >= 560 && viewer.ActualHeight >= 350, "Stability fixture requires a spacious viewport.");
        foreach (var target in new[] { DevelopTarget.Sky, DevelopTarget.Ground, DevelopTarget.Full, DevelopTarget.Sky })
        {
            model.SelectDevelopTarget(target);
            viewer.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            viewer.UpdateLayout();
            var updated = image.TranslatePoint(new Point(), viewer);
            Assert(Math.Abs(updated.X - position.X) < .1 && Math.Abs(updated.Y - position.Y) < .1, $"Selection toolbar moved the photo: {position} -> {updated}, viewport {viewer.RenderSize}.");
            Assert(Math.Abs(image.ActualWidth - size.Width) < .1 && Math.Abs(image.ActualHeight - size.Height) < .1, "Selection toolbar resized the photo.");
        }
    }

    private static void VerifySelectionHeader(MainWindow window, ImageViewport viewer, WrapPanel tools, MainWindowViewModel model)
    {
        var bottom = tools.TranslatePoint(new Point(0, tools.ActualHeight), window);
        var top = viewer.TranslatePoint(new Point(), window);
        Assert(bottom.Y <= top.Y, "Selection controls overlap the photo viewport.");
        foreach (var button in Descendants(tools).OfType<Button>())
        {
            Assert(Math.Abs(button.Width - 28) < .01 && Math.Abs(button.Height - 28) < .01, "Selection action is not a compact icon.");
            Assert(button.ToolTip?.ToString() == AutomationProperties.GetName(button) && AutomationProperties.GetName(button).Length > 0, "Selection icon lacks a localized tooltip or accessible name.");
        }
        var background = (Slider)window.FindName("ViewerBackgroundSlider");
        Assert(background.Minimum == 0 && Math.Abs(background.Maximum - 255) < .01, "Viewer background slider has the wrong range.");
        foreach (byte level in new byte[] { 0, 128, 255 })
        {
            background.Value = level;
            var color = model.ViewerBackground.Color;
            Assert(color.R == level && color.G == level && color.B == level, "Viewer background does not match its displayed gray value.");
        }
        background.Value = 0;
    }
    private static void CaptureSelectionToolbar(WrapPanel tools, string language)
    {
        double originalWidth = tools.Width;
        string directory = Path.GetFullPath("artifacts/toolbar-ux-review");
        Directory.CreateDirectory(directory);
        foreach (int width in new[] { 640, 440 })
        {
            tools.Width = width;
            tools.Measure(new Size(width, double.PositiveInfinity));
            tools.Arrange(new Rect(0, 0, width, tools.DesiredSize.Height));
            tools.UpdateLayout();
            foreach (var control in Descendants(tools).OfType<FrameworkElement>().Where(c => c is Button or ComboBox or Slider or TextBox or CheckBox))
            {
                var position = control.TranslatePoint(new Point(), tools);
                Assert(position.X >= -.1 && position.X + control.ActualWidth <= width + .1, "Selection toolbar clips a control at width " + width);
            }
            var drawing = new System.Windows.Media.DrawingVisual();
            using (var context = drawing.RenderOpen())
            {
                var bounds = new Rect(0, 0, width, tools.ActualHeight);
                context.DrawRectangle((System.Windows.Media.Brush)tools.FindResource("PanelBackgroundBrush"), null, bounds);
                context.DrawRectangle(new System.Windows.Media.VisualBrush(tools), null, bounds);
            }
            var capture = new System.Windows.Media.Imaging.RenderTargetBitmap(width, (int)Math.Ceiling(tools.ActualHeight), 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            capture.Render(drawing);
            var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
            encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(capture));
            using var output = File.Create(Path.Combine(directory, $"toolbar-{language}-{width}.png"));
            encoder.Save(output);
        }
        tools.Width = originalWidth;
    }
    private static void TestSwitchPhotoDraft(MainWindowViewModel model)
    {
        model.SelectDevelopTarget(DevelopTarget.Sky);
        model.EditingDevelopMask!.Strokes.Clear();
        model.SelectedFrame = model.Frames[1];
        Assert(model.EditingDevelopMask is null && model.DevelopTarget == DevelopTarget.Full, "Changing photos retained another photo's draft selection.");
        Assert(model.Frames[0].Model.DevelopMask?.Strokes.Count == 1 && model.Frames[1].Model.DevelopMask is null, "Changing photos committed an unapproved selection.");
        model.SelectedFrame = model.Frames[0];
    }

    private static void TestCopySelection(MainWindowViewModel model)
    {
        model.SelectDevelopTarget(DevelopTarget.Sky);
        model.ApplyDevelopMaskToAll = true;
        PumpSelectionTask(model.AcceptDevelopSelectionAsync());
        var first = model.Frames[0].Model.DevelopMask!;
        var second = model.Frames[1].Model.DevelopMask!;
        Assert(JsonSerializer.Serialize(first) == JsonSerializer.Serialize(second), "Apply to all did not copy the approved area.");
        Assert(!ReferenceEquals(first.Strokes[0].Points, second.Strokes[0].Points), "Copied selections share mutable stroke points.");
        Assert(model.Frames.All(f => f.Model.Development.IsNeutral), "Copying selections changed development settings.");
        var saved = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(model.CreateDocument()))!;
        Assert(saved.Frames.All(f => f.DevelopMask is { IsDefined: true }), "Per-photo selections did not persist.");
    }

    private static void TestPerPhotoSelection(MainWindowViewModel model)
    {
        model.SelectDevelopTarget(DevelopTarget.Sky);
        model.DetectDevelopMaskPerPhoto = true;
        PumpSelectionTask(model.AcceptDevelopSelectionAsync());
        var mask = SkyMaskRasterizer.Rasterize(model.Frames[2].Model.DevelopMask!, 320, 200);
        Assert(mask[110 * 320 + 160] > .99, "Per-photo detection reused the first photo's lower horizon.");
        Assert(model.Frames[2].Model.DevelopMask!.Strokes.Count == 0, "Separate detection copied another photo's edits.");
    }

    private static void PumpSelectionTask(Task operation)
    {
        if (operation.IsCompleted) { operation.GetAwaiter().GetResult(); return; }
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(10) };
        var watch = System.Diagnostics.Stopwatch.StartNew();
        timer.Tick += (_, _) => { if (operation.IsCompleted || watch.Elapsed > TimeSpan.FromSeconds(15)) { frame.Continue = false; } };
        timer.Start();
        try { Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); }
        Assert(operation.IsCompleted, "Selection operation timed out.");
        operation.GetAwaiter().GetResult();
    }

    private static void WriteSelectionFixture(WpfImageCodec codec)
    {
        string directory = Path.GetFullPath("artifacts/selection-review");
        Directory.CreateDirectory(directory);
        var document = new ProjectDocument { Name = "Selection verification" };
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, i + ".tiff");
            codec.EncodeLinear(SelectionLandscape(.1, true, .5 + i * .1), path);
            document.Frames.Add(new ImageFrame { FilePath = path, PixelWidth = 320, PixelHeight = 200, IsIncluded = i < 2 });
        }
        PumpSelectionTask(new ProjectSessionService().SaveAsync(document, Path.Combine(directory, "selection.stproj"), CancellationToken.None));
    }
}
