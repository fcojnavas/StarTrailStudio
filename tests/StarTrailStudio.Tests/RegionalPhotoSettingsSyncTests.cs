using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Controls;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static void TestRegionalPhotoSettingsSync(WpfImageCodec codec, string directory)
    {
        Console.WriteLine("Regional sync: preparing photos.");
        var dialogs = new StackPreviewDialogs();
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "regional-sync.stproj")), new ThemeService(), new LanguageService());
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, $"regional-sync-{i}.jpg");
            codec.EncodeLinear(SelectionLandscape(1, false), path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 320, PixelHeight = 200 }));
        }
        var window = new MainWindow { DataContext = model, Width = 1600, Height = 1000 };
        Application.Current.MainWindow = window;
        try
        {
            Console.WriteLine("Regional sync: opening window.");
            window.Show();
            model.SelectedFrame = model.Frames[0];
            WaitDevelopPreview(model);
            model.SelectDevelopTarget(DevelopTarget.Ground);
            PumpSelectionTask(model.BeginDevelopSelectionAsync());
            PumpSelectionTask(model.AcceptDevelopSelectionAsync());
            Console.WriteLine("Regional sync: editing controls.");
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var sync = Descendants(window).OfType<ToggleButton>().Single(c => AutomationProperties.GetAutomationId(c) == "CopyDevelopRegion");
            var exposure = Descendants(window).OfType<Slider>().Single(c => AutomationProperties.GetAutomationId(c) == "Develop_ExposureSlider");
            exposure.Value = -.7;
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            var temperature = Descendants(window).OfType<Slider>().Single(c => AutomationProperties.GetAutomationId(c) == "Develop_TemperatureKelvinSlider");
            temperature.Value = 4500;
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert(model.Frames.Skip(1).All(f => f.Model.Development.IsNeutral), "Independent ground editing changed another photo.");
            sync.IsChecked = true;
            window.Dispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);
            Assert(model.Frames.All(f => Math.Abs(f.Model.Development.Ground.Exposure + .7) < 1e-8), "Ground exposure was not synchronized from the UI.");
            Assert(model.Frames.All(f => Math.Abs(f.Model.Development.Ground.TemperatureKelvin - 4500) < 1e-8), "Ground temperature was not synchronized from the UI.");
            Assert(model.Frames.All(f => f.Model.Development.Full.IsNeutral && f.Model.Development.Sky.IsNeutral), "Ground synchronization changed another region.");
            var expected = RegionalDevelop.Apply(codec.DecodeLinear(model.Frames[0].FilePath), model.Frames[0].Model.Development, model.Frames[0].Model.DevelopMask!, CancellationToken.None);
            model.RemoveNonStellarTrails = false;
            model.AlignFrames = false;
            PumpSelectionTask(RunVersionCommandAsync(model.StackCommand));
            var version = model.SelectedFrame.StackVersion!;
            Assert(version.Pixels.Zip(expected.Data).All(p => Math.Abs(p.First - p.Second) < 1e-6), "Stacking did not preserve synchronized regional development.");
            model.SelectedFrame = model.Frames[1];
            WaitDevelopPreview(model);
            Assert(model.DevelopTarget == DevelopTarget.Ground && Math.Abs(model.Develop.Exposure + .7) < 1e-8 && Math.Abs(model.Develop.TemperatureKelvin - 4500) < 1e-8, "Returning to a photo hides the edited ground values.");
            exposure = Descendants(window).OfType<Slider>().Single(c => AutomationProperties.GetAutomationId(c) == "Develop_ExposureSlider");
            temperature = Descendants(window).OfType<Slider>().Single(c => AutomationProperties.GetAutomationId(c) == "Develop_TemperatureKelvinSlider");
            Assert(Math.Abs(exposure.Value + .7) < 1e-8 && Math.Abs(temperature.Value - 4500) < 1e-8, "Photo controls do not display the saved ground values.");
            model.SelectDevelopTarget(DevelopTarget.Sky);
            PumpSelectionTask(model.BeginDevelopSelectionAsync());
            Assert(model.EditingDevelopMask is not null, "Draft-discard check did not start editing.");
            model.SelectedFrame = model.Frames[0];
            Assert(model.EditingDevelopMask is null && model.DevelopTarget == DevelopTarget.Full, "Navigation retained an unapproved selection.");
            Assert(dialogs.Error.Length == 0, "Regional synchronization reported an error: " + dialogs.Error);
        }
        finally
        {
            window.Close();
            model.SelectedFrame = null;
            WaitDevelopPreview(model);
        }
    }
}
