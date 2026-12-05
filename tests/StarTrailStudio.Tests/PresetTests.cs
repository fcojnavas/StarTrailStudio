using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using StarTrailStudio.App.Controls;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunPresetTestsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-presets-" + Guid.NewGuid().ToString("N"));
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                Directory.CreateDirectory(directory);
                TestPresetLibrary(directory);
                TestPresetApplication(directory);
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

    private static void TestPresetLibrary(string directory)
    {
        string path = Path.Combine(directory, "library.json");
        var store = new AdjustmentPresetStore(path);
        Assert(store.Load().Count == 0, "A missing preset library must start empty.");
        store.Save([new() { Name = "Night", Development = new() { Exposure = .5 } }, new() { Name = "Night", Pollution = new() { Enabled = true, Strength = 60, Feather = .02 } }]);
        Assert(new AdjustmentPresetStore(path).Load().Count == 2, "Separate preset types did not survive restarting the library.");
        byte[] before = File.ReadAllBytes(path);
        bool rejected = false;
        try { store.Save([new() { Name = "Invalid", Pollution = new() { Strength = double.NaN } }]); }
        catch (InvalidDataException) { rejected = true; }
        Assert(rejected && File.ReadAllBytes(path).SequenceEqual(before), "Invalid presets damaged the saved library.");
        rejected = false;
        try { store.Save([new() { Name = "Night", Development = new() }, new() { Name = "night", Development = new() }]); }
        catch (InvalidDataException) { rejected = true; }
        Assert(rejected && File.ReadAllBytes(path).SequenceEqual(before), "Duplicate names overwrote the library.");
    }

    private static MainWindowViewModel PresetModel(WpfImageCodec codec, string directory, string library)
    {
        var model = new MainWindowViewModel(codec, new StackPreviewDialogs(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService(), new AdjustmentPresetStore(library));
        for (int i = 0; i < 3; i++)
        {
            string path = Path.Combine(directory, "photo-" + i + ".tiff");
            if (!File.Exists(path)) { codec.EncodeLinear(SelectionLandscape(.1, true), path); }
            var frame = new ImageFrame { FilePath = path, IsIncluded = i < 2 };
            new CaptureWhiteBalance(4000 + i * 1000, TemperatureOrigin.Camera).Attach(frame.Development);
            frame.DevelopMask = new() { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)] };
            model.Frames.Add(new(frame));
        }
        model.SelectedFrame = model.Frames[0];
        WaitDevelopPreview(model);
        return model;
    }

    private static void TestPresetApplication(string directory)
    {
        var codec = new WpfImageCodec();
        string library = Path.Combine(directory, "application-presets.json");
        var model = PresetModel(codec, directory, library);
        var window = new MainWindow { DataContext = model, Width = 1400, Height = 900 };
        Application.Current.MainWindow = window;
        try
        {
            window.Show();
            model.Develop.Exposure = .4;
            model.Develop.TemperatureKelvin = 5800;
            Assert(model.SavePreset(false, "  Warm night  "), "Could not save current development.");
            Assert(model.SelectedDevelopPreset!.Name == "Warm night" && model.SelectedDevelopPreset.Development!.CaptureTemperature is null, "Presets retained capture metadata or untrimmed names.");
            model.Develop.Exposure = .8;
            Assert(!model.SavePreset(false, "warm night"), "Duplicate preset replaced values without confirmation.");
            Assert(model.SavePreset(false, "Warm night", true) && model.DevelopPresets.Count == 1, "Confirmed replacement produced duplicate presets.");
            var saved = model.SelectedDevelopPreset;
            var secondProject = PresetModel(codec, directory, library);
            Assert(secondProject.DevelopPresets.Count == 1 && Numeric.NearlyEqual(secondProject.DevelopPresets[0].Development!.Exposure, .8), "New projects did not reuse the saved library.");
            secondProject.SelectedFrame = null;
            WaitDevelopPreview(secondProject);
            model.SelectedFrame = model.Frames[1];
            model.SelectedDevelopPreset = saved;
            Assert(model.Develop.IsNeutral, "Choosing a preset changed the photo before Apply.");
            model.ResetUndoHistory();
            model.ApplyPreset(false);
            Assert(Numeric.NearlyEqual(model.Develop.Exposure, .8) && Numeric.NearlyEqual(model.Develop.ReferenceTemperature, 5000) && Numeric.NearlyEqual(model.Develop.CaptureTemperature!.Value, 5000), "Applying a preset lost destination white balance metadata.");
            Assert(!ReferenceEquals(model.Develop, saved.Development), "Applied settings share the saved preset object.");
            var source = codec.DecodeLinear(model.SelectedFrame.FilePath);
            var expectedSettings = new DevelopSettings { Exposure = .8, KelvinTemperature = 5800, ReferenceTemperature = 5000, CaptureTemperature = 5000, WhiteBalance = WhiteBalancePreset.Custom };
            var expected = BasicDevelop.Apply(source, expectedSettings);
            var actual = RegionalDevelop.Apply(source, model.ActiveDevelopment, model.SelectedFrame.Model.DevelopMask!);
            Assert(actual.Data.Zip(expected.Data).All(p => Math.Abs(p.First - p.Second) < 1e-6), "Destination temperature produced the wrong developed pixels.");
            model.UndoCommand.Execute(null);
            Assert(model.Develop.IsNeutral, "Preset application was not undoable.");
            model.SelectDevelopTarget(DevelopTarget.Sky);
            PumpSelectionTask(model.AcceptDevelopSelectionAsync());
            model.ApplyPreset(false);
            Assert(model.ActiveDevelopment.Full.IsNeutral && model.ActiveDevelopment.Ground.IsNeutral && Numeric.NearlyEqual(model.ActiveDevelopment.Sky.Exposure, .8), "A regional preset changed other regions.");
            model.SynchronizeDevelopAutomatically = true;
            model.Frames[0].Model.Development.Sky.Exposure = 0;
            model.ApplyPreset(false);
            Assert(Numeric.NearlyEqual(model.Frames[0].Model.Development.Sky.Exposure, .8) && model.Frames[2].Model.Development.IsNeutral, "Development presets ignored synchronization scope.");
            model.SynchronizeDevelopAutomatically = false;
            model.SelectDevelopTarget(DevelopTarget.Full);
            TestPollutionPresets(codec, model, window);
            VerifyPresetLocalization(window, model);
            model.SelectedDevelopPreset = saved;
            model.RemovePreset(false);
            Assert(model.DevelopPresets.Count == 0 && new AdjustmentPresetStore(library).Load().All(p => p.Pollution is not null), "Deleting a preset did not persist or removed another type.");
            model.SelectedFrame = null;
            WaitDevelopPreview(model);
        }
        finally { window.Close(); }
    }

    private static void TestPollutionPresets(WpfImageCodec codec, MainWindowViewModel model, Window window)
    {
        model.ActiveLightPollution.Enabled = true;
        model.ActiveLightPollution.Strength = 70;
        model.ActiveLightPollution.SkyExposure = .5;
        model.ActiveLightPollution.Mask = new() { Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)], Feather = .04 };
        model.StudioChanged("ActiveLightPollution.Enabled");
        Assert(model.SavePreset(true, "Urban sky"), "Could not save pollution values.");
        string snapshot = JsonSerializer.Serialize(model.SelectedPollutionPreset);
        Assert(!snapshot.Contains("Polygon", StringComparison.Ordinal) && !snapshot.Contains("Strokes", StringComparison.Ordinal), "Pollution presets stored mask geometry.");
        model.SelectedFrame = model.Frames[0];
        var polygon = new List<ImagePoint> { new(0, 0), new(1, 0), new(1, .3), new(0, .3) };
        model.ActiveLightPollution.Mask = new() { Polygon = polygon.ToList() };
        window.UpdateLayout();
        foreach (var section in Descendants(window).OfType<Expander>().Where(e => e.Tag?.ToString() == "light-pollution")) { section.IsExpanded = true; }
        window.UpdateLayout();
        model.ApplyPreset(true);
        window.UpdateLayout();
        var enabled = Descendants(window).OfType<CheckBox>().Single(c => AutomationProperties.GetAutomationId(c) == "PhotoPollutionEnabled");
        Assert(enabled.IsChecked == true, "Applying a pollution preset did not refresh its enabled state in the UI.");
        Assert(model.ActiveLightPollution.Mask.Polygon.SequenceEqual(polygon) && Numeric.NearlyEqual(model.ActiveLightPollution.Mask.Feather, .04), "Applying pollution values replaced mask geometry.");
        var expected = RegionalDevelop.Apply(codec.DecodeLinear(model.SelectedFrame.FilePath), model.ActiveDevelopment, model.SelectedFrame.Model.DevelopMask!);
        new LightPollutionCorrection(expected.Copy(), model.ActiveLightPollution).Apply(expected);
        PumpSelectionTask(model.RefreshLightPollutionPreviewAsync());
        AssertPollutionPreview(model, expected.ToPixels(), "Pollution preset");
        model.SynchronizePollutionAutomatically = true;
        model.Frames[1].Model.LightPollution!.Mask.Polygon = [new(0, 0), new(1, 0), new(1, .4), new(0, .4)];
        var destination = model.Frames[1].Model.LightPollution!;
        var targetMask = destination.Mask.Polygon.ToArray();
        model.ApplyPreset(true);
        Assert(model.Frames[1].Model.LightPollution!.Mask.Polygon.SequenceEqual(targetMask) && model.Frames[2].Model.LightPollution is null, "Preset synchronization changed mask geometry or an unchecked photo.");
        model.SynchronizePollutionAutomatically = false;
        model.IsTimelapse = true;
        model.ApplyPreset(true);
        Assert(model.ActiveLightPollution.Enabled && Numeric.NearlyEqual(model.ActiveLightPollution.Strength, 70), "Pollution preset could not be reused in Timelapse.");
        model.IsTimelapse = false;
    }

    private static void VerifyPresetLocalization(Window window, MainWindowViewModel model)
    {
        foreach (var (command, expected) in new[] { (model.EnglishCommand, "Apply preset"), (model.SpanishCommand, "Aplicar preset") })
        {
            command.Execute(null);
            window.UpdateLayout();
            var apply = Descendants(window).OfType<Button>().Single(b => AutomationProperties.GetAutomationId(b) == "DevelopPresetApply");
            Assert(AutomationProperties.GetName(apply) == expected, "Preset controls did not localize accessible names.");
        }
    }
}
