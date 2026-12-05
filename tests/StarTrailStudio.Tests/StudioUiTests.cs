using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestDevelopUi()
    {
        TestSectionIndicatorBackgroundNotification();
        var codec = new StarTrailStudio.App.Services.WpfImageCodec();
        var colors = new PixelBuffer(5, 1, [0, 0, 255, 255, 0, 255, 0, 255, 255, 0, 0, 255, 255, 255, 255, 255, 0, 0, 0, 255]);
        var histogram = new RgbHistogram { Image = codec.ToBitmapSource(colors) };
        Assert(histogram.SampleCount == 5 && Enumerable.Range(0, 3).All(c => histogram.Count(c, 255) == 2 && histogram.Count(c, 0) == 3), "Histogram RGB bins disagree with displayed samples.");
        histogram.Image = null;
        Assert(histogram.SampleCount == 0 && histogram.Count(0, 255) == 0, "Histogram retained an old image.");
        TestDevelopStackCache(codec);
        TestPhotoDevelopSync(codec);
    }

    private static void TestSectionIndicatorBackgroundNotification()
    {
        var model = new MainWindowViewModel(new StarTrailStudio.App.Services.WpfImageCodec(), new StarTrailStudio.App.Services.DialogService(), new StarTrailStudio.App.Services.ProjectSessionService(), new StarTrailStudio.App.Services.ThemeService(), new StarTrailStudio.App.Services.LanguageService());
        var indicator = new SectionIndicator { Key = "comet", DataContext = model };
        Assert(indicator.State == SectionState.Default, "Neutral comet indicator must be hidden.");
        Task.Run(() => model.CometEnabled = true).GetAwaiter().GetResult();
        indicator.Dispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.ApplicationIdle);
        Assert(indicator.State == SectionState.Active && indicator.Visibility == Visibility.Visible, "Background notification did not refresh the indicator on its dispatcher.");
        indicator.DataContext = null;
    }

    private static void AssertStackPreviewSamples(MainWindowViewModel model, System.Windows.Media.Imaging.BitmapSource expected)
    {
        var actual = model.PreviewImage!;
        Assert(model.SelectedFrame?.IsFinalImage == true && actual.PixelWidth == expected.PixelWidth && actual.PixelHeight == expected.PixelHeight && actual.Format == expected.Format, "Zoom changed the selected stack or its dimensions/format.");
        int stride = (expected.PixelWidth * expected.Format.BitsPerPixel + 7) / 8;
        var before = new byte[stride * expected.PixelHeight];
        var after = new byte[before.Length];
        expected.CopyPixels(before, stride, 0);
        actual.CopyPixels(after, stride, 0);
        Assert(before.SequenceEqual(after), "Zoom changed the completed stack samples.");
    }

    private static void TestPhotoDevelopSync(StarTrailStudio.App.Services.WpfImageCodec codec)
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StarTrails-sync-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        var model = new MainWindowViewModel(codec, new ReviewVersionDialogs(), new StarTrailStudio.App.Services.ProjectSessionService(System.IO.Path.Combine(directory, "recovery.stproj")), new StarTrailStudio.App.Services.ThemeService(), new StarTrailStudio.App.Services.LanguageService());
        var window = new StarTrailStudio.App.MainWindow { DataContext = model };
        try
        {
            var image = new LinearImage(32, 32);
            Array.Fill(image.Data, .08f);
            for (int i = 0; i < 3; i++)
            {
                string path = System.IO.Path.Combine(directory, i + ".tiff");
                codec.EncodeLinear(image, path);
                model.Frames.Add(new FrameItemViewModel(new StarTrailStudio.Core.Models.ImageFrame { FilePath = path, PixelWidth = 32, PixelHeight = 32 }));
            }
            model.Sky.Feather = 0;
            new StarTrailStudio.Core.Models.CaptureWhiteBalance(4070, StarTrailStudio.Core.Models.TemperatureOrigin.Camera).Attach(model.Frames[0].Model.Development);
            model.Sky.Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)];
            var list = (ListBox)window.FindName("FrameList");
            var root = (FrameworkElement)window.Content;
            root.DataContext = model;
            root.Measure(new Size(1440, 790));
            root.Arrange(new Rect(0, 0, 1440, 790));
            root.UpdateLayout();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.DataBind);
            list.SelectedItems.Add(model.Frames[0]);
            list.SelectedItems.Add(model.Frames[1]);
            Assert(model.SelectedFrame == model.Frames[1] && model.SelectedPhotos.Count == 2, $"Multi-selection must retain the last selected photo as the sync source. Items={list.Items.Count}, selected={list.SelectedItems.Count}, model={model.SelectedPhotos.Count}, active={model.SelectedFrame?.FilePath}");
            AssertPhotoSyncScope(model);
            CaptureDevelopTargets(root);
            var result = model.GetStackResultAsync(model.Frames.Select(f => f.FilePath).ToArray(), null, new InlineProgress<StarTrailStudio.App.Services.StackProgress>(_ => { }), CancellationToken.None).GetAwaiter().GetResult();
            Assert(result.Pixels[0] > result.Pixels[(31 * 32) * 4], "Stacking ignored regional development on its source photographs.");
            model.SelectedFrame = null;
            WaitDevelopPreview(model);
        }
        finally { window.Close(); System.IO.Directory.Delete(directory, true); }
    }

    private static void CaptureDevelopTargets(FrameworkElement root)
    {
        root.UpdateLayout();
        foreach (var section in Descendants(root).OfType<Expander>().ToArray())
        {
            section.IsExpanded = section.Header?.ToString() is "Revelado · Básicos" or "Develop · Basic" or "Histograma RGB" or "RGB histogram";
        }
        root.UpdateLayout();
        var capture = new System.Windows.Media.Imaging.RenderTargetBitmap(1440, 790, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
        capture.Render(root);
        var encoder = new System.Windows.Media.Imaging.PngBitmapEncoder();
        encoder.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(capture));
        System.IO.Directory.CreateDirectory("artifacts");
        using var stream = System.IO.File.Create("artifacts/develop-regions-ui.png");
        encoder.Save(stream);
    }

    private static void AssertPhotoSyncScope(MainWindowViewModel model)
    {
        model.Frames[0].IsIncluded = false;
        model.Frames[0].Model.Development.Ground.Exposure = -.5;
        model.SelectDevelopTarget(StarTrailStudio.Core.Models.DevelopTarget.Sky);
        PumpSelectionTask(model.AcceptDevelopSelectionAsync());
        model.Develop.Exposure = 1;
        model.SynchronizeDevelop();
        Assert(model.Frames[0].Model.Development.Sky.IsNeutral && Numeric.NearlyEqual(model.Frames[0].Model.Development.Ground.Exposure, -.5), "Sync modified an unchecked photo.");
        Assert(Numeric.NearlyEqual(model.Frames[2].Model.Development.Sky.Exposure, 1), "Sync did not use the Frames checkboxes.");
        model.Develop.Exposure = 2;
        Assert(Numeric.NearlyEqual(model.Frames[2].Model.Development.Sky.Exposure, 1), "Synchronized photos share mutable settings.");
        model.SelectDevelopTarget(StarTrailStudio.Core.Models.DevelopTarget.Ground);
        PumpSelectionTask(model.AcceptDevelopSelectionAsync());
        model.Develop.Exposure = -1;
        model.SynchronizeDevelop();
        Assert(Numeric.NearlyEqual(model.Frames[2].Model.Development.Sky.Exposure, 1) && Numeric.NearlyEqual(model.Frames[2].Model.Development.Ground.Exposure, -1), "The second ground pass lost the first sky pass.");
        model.SelectedFrame = model.Frames[0];
        model.SelectDevelopTarget(StarTrailStudio.Core.Models.DevelopTarget.Ground);
        PumpSelectionTask(model.AcceptDevelopSelectionAsync());
        Assert(Numeric.NearlyEqual(model.Develop.Exposure, -.5), "Switching targets lost independent settings.");
        model.ResetDevelop();
        Assert(Numeric.NearlyEqual(model.Develop.TemperatureKelvin, 4070), "Reset lost the photo's capture temperature.");
        Assert(model.Frames[0].Model.Development.Ground.IsNeutral && model.Frames[0].Model.Development.Sky.IsNeutral, "Reset must affect only the active region.");
        model.Frames[0].IsIncluded = true;
    }
    private static void TestDevelopStackCache(StarTrailStudio.App.Services.WpfImageCodec codec)
    {
        string directory = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "StarTrails-develop-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(directory);
        try
        {
            string path = System.IO.Path.Combine(directory, "frame.tiff");
            var input = new LinearImage(2400, 32);
            Array.Fill(input.Data, .08f);
            codec.EncodeLinear(input, path);
            var source = codec.DecodeLinear(path);
            var model = new MainWindowViewModel(codec, new ReviewVersionDialogs(), new StarTrailStudio.App.Services.ProjectSessionService(System.IO.Path.Combine(directory, "recovery.stproj")), new StarTrailStudio.App.Services.ThemeService(), new StarTrailStudio.App.Services.LanguageService());
            model.Frames.Add(new FrameItemViewModel(new StarTrailStudio.Core.Models.ImageFrame { FilePath = path, PixelWidth = 2400, PixelHeight = 32 }));
            model.Develop.Exposure = 1;
            int reads = 0;
            var progress = new InlineProgress<StarTrailStudio.App.Services.StackProgress>(_ => reads++);
            var first = model.GetStackResultAsync([path], null, progress, CancellationToken.None).GetAwaiter().GetResult();
            var expected = StarTrailStudio.Processing.BasicDevelop.Apply(source, model.Develop).ToPixels();
            Assert(first.Pixels.SequenceEqual(expected.Pixels), "Stack did not apply development.");
            int firstReads = reads;
            model.Develop.Exposure = -1;
            var second = model.GetStackResultAsync([path], null, progress, CancellationToken.None).GetAwaiter().GetResult();
            expected = StarTrailStudio.Processing.BasicDevelop.Apply(source, model.Develop).ToPixels();
            Assert(second.Pixels.SequenceEqual(expected.Pixels) && reads == firstReads, "Development accumulated changes or recomputed the stack.");
            model.Develop.Exposure = 0;
            var reset = model.GetStackResultAsync([path], null, progress, CancellationToken.None).GetAwaiter().GetResult();
            Assert(reset.Pixels.SequenceEqual(source.ToPixels().Pixels) && reads == firstReads, "Neutral reset lost the original linear stack.");
            Assert(model.CreateDocument().Develop == model.Develop, "Project does not capture development settings.");
            TestDevelopPreviewResolution(model, reset);
        }
        finally { System.IO.Directory.Delete(directory, true); }
    }

    private static void TestDevelopPreviewResolution(MainWindowViewModel model, PixelBuffer result)
    {
        model.SetFinalImage(result);
        model.Develop.Exposure = 1;
        WaitDevelopPreview(model);
        Assert(model.PreviewImage?.PixelWidth == 1600 && model.PreviewPixelWidth == 2400, "Fit development preview lost native dimensions.");
        model.IsActualSize = true;
        WaitDevelopPreview(model);
        Assert(model.PreviewImage?.PixelWidth == 2400, "100% development preview is not native resolution.");
    }

    private static void WaitDevelopPreview(MainWindowViewModel model)
    {
        var frame = new System.Windows.Threading.DispatcherFrame();
        var previousContext = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());
        Task operation = model.RefreshDevelopPreviewAsync();
        var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        var timeout = System.Diagnostics.Stopwatch.StartNew();
        timer.Tick += (_, _) => { if (operation.IsCompleted || timeout.Elapsed > TimeSpan.FromSeconds(10)) { frame.Continue = false; } };
        timer.Start();
        try { System.Windows.Threading.Dispatcher.PushFrame(frame); }
        finally { timer.Stop(); SynchronizationContext.SetSynchronizationContext(previousContext); }
        Assert(operation.IsCompletedSuccessfully, $"Development preview did not complete: {operation.Status} {operation.Exception}");
    }

    private static void AssertSkyNoiseControls(FrameworkElement root, MainWindowViewModel model)
    {
        foreach (bool spanish in new[] { true, false })
        {
            (spanish ? model.SpanishCommand : model.EnglishCommand).Execute(null);
            root.UpdateLayout();
            var studio = Descendants(root).OfType<StudioControls>().First(c => !c.Video);
            ExpandTrailsSections(studio, spanish);
            AssertKelvinControl(studio, model);
            root.UpdateLayout();
            string label = spanish ? "Reducción de ruido del cielo" : "Sky noise reduction";
            Assert(Descendants(studio).OfType<TextBlock>().Any(t => t.Text == label), "Sky noise block is not localized.");
            var enabled = Descendants(studio).OfType<CheckBox>().Single(c => BindingOperations.GetBinding(c, CheckBox.IsCheckedProperty)?.Path.Path == "Advanced.SkyNoise.Enabled");
            string help = spanish ? "Para cámara fija" : "For a fixed camera";
            Assert(enabled.ToolTip is string tip && tip.StartsWith(help, StringComparison.Ordinal), "Noise reduction help is missing or not localized.");
            Assert(!Descendants(studio).OfType<TextBlock>().Any(t => t.Text.StartsWith(help, StringComparison.Ordinal)), "Help must appear in a tooltip instead of the options panel.");
            enabled.IsChecked = true;
            enabled.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Assert(model.Advanced.SkyNoise.Enabled, "Sky noise toggle binding failed.");
            var indicator = Descendants(studio).OfType<SectionIndicator>().Single(i => i.Key == "sky-noise");
            AssertIndicatorState(indicator, SectionState.Active);
            enabled.IsChecked = false;
            enabled.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var sliders = Descendants(studio).OfType<NumericSlider>().ToArray();
            var radius = sliders.Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == "Advanced.SkyNoise.Radius");
            Descendants(radius).OfType<Slider>().Single().Value = 3;
            Assert(model.Advanced.SkyNoise.Radius == 3, "Sky noise radius binding failed.");
            var strength = sliders.Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == "Advanced.SkyNoise.Strength");
            Descendants(strength).OfType<Slider>().Single().Value = 75;
            Assert(Numeric.NearlyEqual(model.Advanced.SkyNoise.Strength, 75), "Sky noise strength binding failed.");
            Assert(indicator.State == SectionState.Inactive, "Disabled effects must retain a modified indicator.");
            Assert(((string)indicator.ToolTip).StartsWith(spanish ? "Ajustes modificados" : "Modified settings", StringComparison.Ordinal), "Indicator tooltip is not localized.");
            Descendants(radius).OfType<Slider>().Single().Value = 2;
            Descendants(strength).OfType<Slider>().Single().Value = 60;
            AssertIndicatorState(indicator, SectionState.Default);
            Assert(Descendants(studio).OfType<SectionIndicator>().Single(i => i.Key == "histogram").Visibility == Visibility.Collapsed, "The histogram must not have a settings indicator.");
        }
        model.SpanishCommand.Execute(null);
    }

    private static void AssertIndicatorState(SectionIndicator indicator, SectionState expected)
    {
        Assert(indicator.State == expected, "Section indicator does not reflect the settings.");
        Assert(indicator.Visibility == (expected == SectionState.Default ? Visibility.Collapsed : Visibility.Visible), "Default section indicators must be hidden.");
    }

    private static void AssertKelvinControl(StudioControls studio, MainWindowViewModel model)
    {
        var control = Descendants(studio).OfType<NumericSlider>().Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == "Develop.TemperatureKelvin");
        var slider = Descendants(control).OfType<Slider>().Single();
        Assert(slider.FocusVisualStyle is null && slider.Background is System.Windows.Media.LinearGradientBrush, "Kelvin needs a gradient and no focus outline.");
        var settings = model.Develop;
        var saved = (settings.KelvinTemperature, settings.Temperature, settings.WhiteBalance, settings.RedBalance, settings.BlueBalance);
        slider.Value = 4500;
        slider.Value = 4600;
        Assert(Numeric.NearlyEqual(model.Develop.TemperatureKelvin, 4600), "Kelvin slider did not update development.");
        Assert(Descendants(studio).Contains(control), "Changing Kelvin replaced the slider during a drag.");
        var combo = Descendants(studio).OfType<ComboBox>().Single(c => BindingOperations.GetBinding(c, System.Windows.Controls.Primitives.Selector.SelectedValueProperty)?.Path.Path == "Develop.WhiteBalance");
        Assert(Equals(combo.SelectedValue, StarTrailStudio.Core.Models.WhiteBalancePreset.Custom), "Kelvin did not update the preset label.");
        (settings.KelvinTemperature, settings.Temperature, settings.WhiteBalance, settings.RedBalance, settings.BlueBalance) = saved;
        control.GetBindingExpression(NumericSlider.ValueProperty)!.UpdateTarget();
        model.DevelopChanged();
    }

    private static void ExpandTrailsSections(StudioControls studio, bool spanish)
    {
        var sections = Descendants(studio).OfType<Expander>().ToArray();
        string[] headers = spanish ? ["Histograma RGB", "Revelado · Básicos", "Apilado", "Reducción de ruido del cielo", "Contaminación lumínica", "Relleno de trazas"] : ["RGB histogram", "Develop · Basic", "Stacking", "Sky noise reduction", "Light pollution", "Trail gap filling"];
        Assert(sections.Select(s => s.Header).SequenceEqual(headers), "Trails sections are not grouped or localized correctly.");
        if (!spanish)
        {
            Assert(sections.All(s => s.IsExpanded), "Changing language lost the expanded Trails sections.");
        }
        foreach (var section in sections) { section.IsExpanded = true; }
        studio.UpdateLayout();
        var targets = Descendants(studio).OfType<System.Windows.Controls.Primitives.ToggleButton>().Where(b => System.Windows.Automation.AutomationProperties.GetAutomationId(b).StartsWith("DevelopTarget", StringComparison.Ordinal)).ToArray();
        Assert(targets.Select(System.Windows.Automation.AutomationProperties.GetName).SequenceEqual(spanish ? new[] { "Imagen completa", "Cielo", "Suelo" } : new[] { "Whole image", "Sky", "Ground" }), "Regional icon buttons must have localized accessible names.");
        Assert(targets.Count(t => t.IsChecked == true) == 1, "Exactly one development target must be active.");
        Assert(targets.All(t => t.Width <= 32 && t.Height <= 30 && t.ToolTip is string), "Region buttons must be compact with text tooltips.");
        Assert(Descendants(studio).OfType<RgbHistogram>().Count() == 1, "Trails needs an RGB histogram.");
        Assert(Descendants(studio).OfType<RgbHistogram>().Single().ToolTip is null, "The histogram must not display a tooltip.");
        var paths = Descendants(studio).OfType<NumericSlider>().Select(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path).ToHashSet();
        foreach (string name in new[] { "TemperatureKelvin", "Tint", "Exposure", "Contrast", "Highlights", "Shadows", "Whites", "Blacks", "Texture", "Clarity", "Dehaze", "Vibrance", "Saturation" })
        {
            Assert(paths.Contains("Develop." + name), "Missing Basic development control: " + name);
        }
    }

    private static void AssertAboutDialog(string language)
    {
        new StarTrailStudio.App.Services.LanguageService().Apply(language);
        var about = new StarTrailStudio.App.AboutWindow();
        Assert(about.Title == (language == "es" ? "Acerca de…" : "About…"), "About title is not localized.");
        Assert(((TextBlock)about.FindName("VersionText")).Text.EndsWith("0.1.0", StringComparison.Ordinal), "About has an incorrect version.");
        Assert(((TextBlock)about.FindName("AuthorText")).Text.EndsWith("Elessar", StringComparison.Ordinal), "About has an incorrect author.");
        Assert(about.FindName("GuideButton") is null, "About must not contain a second guide entry point.");
        string guide = StarTrailStudio.App.Services.UserGuideService.UserGuidePath;
        Assert(System.IO.File.Exists(guide), "The localized guide was not deployed with the app.");
        Assert(System.IO.File.ReadAllText(guide).Contains("lang=\"" + language + "\"", StringComparison.Ordinal), "The selected guide uses the wrong language.");
        about.Close();
    }

    private static void AssertUntitledProject(MainWindowViewModel model)
    {
        model.SpanishCommand.Execute(null);
        Assert(model.ProjectName == "Proyecto sin título", "The unsaved project name must be Spanish.");
        model.EnglishCommand.Execute(null);
        Assert(model.ProjectName == "Untitled project", "The unsaved project name did not follow the language change.");
        model.NewProjectCommand.Execute(null);
        Assert(model.ProjectName == "Untitled project", "New project reset lost the selected language.");
        model.SpanishCommand.Execute(null);
    }

    private static void AssertSectionContrast(Expander[] sections)
    {
        foreach (var section in sections)
        {
            var header = Descendants(section).OfType<TextBlock>().First(t => t.Text == section.Header.ToString());
            var foreground = ((System.Windows.Media.SolidColorBrush)header.Foreground).Color;
            var background = ((System.Windows.Media.SolidColorBrush)section.FindResource("SectionHeaderBrush")).Color;
            double first = RelativeLuminance(foreground), second = RelativeLuminance(background);
            Assert((Math.Max(first, second) + .05) / (Math.Min(first, second) + .05) >= 4.5, "Section heading contrast is insufficient.");
        }
    }

    private static double RelativeLuminance(System.Windows.Media.Color color) => .2126 * LinearImage.ToLinear(color.R / 255d) + .7152 * LinearImage.ToLinear(color.G / 255d) + .0722 * LinearImage.ToLinear(color.B / 255d);

    private static void AssertTimelapseSections(StudioControls studio, MainWindowViewModel model, FrameworkElement root)
    {
        model.SpanishCommand.Execute(null);
        root.UpdateLayout();
        var sections = Descendants(studio).OfType<Expander>().ToArray();
        Assert(sections.Length == 4, "Timelapse must group its controls in four sections.");
        Assert(sections.Select(s => s.Header).SequenceEqual(new[] { "Secuencia y animación", "Formato y encuadre", "Trazas y reconstrucción", "Exposición y parpadeo" }), "Timelapse section headings are not localized.");
        Assert(sections.All(s => ReferenceEquals(s.Style, studio.FindResource("ToolSection"))), "Timelapse and Trails must share their section style.");
        sections[0].IsExpanded = false;
        sections[2].IsExpanded = true;
        model.EnglishCommand.Execute(null);
        root.UpdateLayout();
        sections = Descendants(studio).OfType<Expander>().ToArray();
        Assert(!sections[0].IsExpanded && sections[2].IsExpanded && Equals(sections[2].Header, "Trails and reconstruction"), "Language changes lost the expanded sections.");
        model.SpanishCommand.Execute(null);
        root.UpdateLayout();
        sections = Descendants(studio).OfType<Expander>().ToArray();
        sections[0].IsExpanded = true;
        sections[2].IsExpanded = false;
        sections[3].IsExpanded = true;
        root.UpdateLayout();
        AssertNumericTimelapseControls(studio, model);
        sections[0].IsExpanded = false;
        root.UpdateLayout();
    }

    private static void AssertNumericTimelapseControls(StudioControls studio, MainWindowViewModel model)
    {
        var controls = Descendants(studio).OfType<NumericSlider>().ToArray();
        var gain = controls.Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == "ActiveLightPollution.SkyExposure");
        Descendants(gain).OfType<Slider>().Single().Value = 1.2;
        Assert(Numeric.NearlyEqual(model.Timelapse.Processing.LightPollution.SkyExposure, 1.2), "Sky gain did not update processing settings.");
        var transition = controls.Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == "ActiveLightPollution.Mask.Feather");
        Descendants(transition).OfType<Slider>().Single().Value = .06;
        Assert(Numeric.NearlyEqual(model.Timelapse.Processing.LightPollution.Mask.Feather, .06), "Sky transition did not update the mask.");
        var radius = controls.Single(c => BindingOperations.GetBinding(c, NumericSlider.ValueProperty)?.Path.Path == "Timelapse.SmoothingRadius");
        var slider = Descendants(radius).OfType<Slider>().Single();
        var number = Descendants(radius).OfType<TextBox>().Single();
        slider.Value = 37;
        Assert(model.Timelapse.SmoothingRadius == 37, "Dragging the temporal radius did not update the model.");
        number.Text = "500";
        number.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Assert(model.Timelapse.SmoothingRadius == 500 && slider.Maximum >= 500, "Typing a radius above the suggested range was clamped.");
        number.Text = "1.5";
        number.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Assert(Validation.GetHasError(number) && model.Timelapse.SmoothingRadius == 500, "Fractional frame counts must not update the model.");
        number.Text = "10";
        number.GetBindingExpression(TextBox.TextProperty)!.UpdateSource();
        Assert(!Validation.GetHasError(number) && model.Timelapse.SmoothingRadius == 10, "Numeric validation did not recover.");
    }
}


