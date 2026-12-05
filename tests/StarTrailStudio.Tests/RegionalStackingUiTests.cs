using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static IEnumerable<(string Name, Func<Task> Run)> RegionalStackingCases() =>
    [
        ("Regional stacking preserves all sixteen combinations and reference pixels", RegionalStackingTests.Numerics),
        ("Regional stacking preserves legacy project defaults and records both methods", RegionalStackingPersistenceTests.Run),
        ("Regional stacking WPF selectors preserve reference, versions, export and project settings", TestRegionalStackingAsync)
    ];

    private static Task TestRegionalStackingAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-regions-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try { await CheckRegionalWindowAsync(directory); await CheckRegionalReferenceAlignmentAsync(directory); await CheckRegionalSingleInputExportAsync(directory); await CheckAutomaticRegionalMaskAsync(directory); await CheckStackingFlowWindowAsync(directory); completion.SetResult(); }
                catch (Exception ex) { completion.SetException(ex); }
                finally { app.Shutdown(); }
            };
            try { app.Run(); }
            finally { Directory.Delete(directory, true); }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static async Task CheckRegionalWindowAsync(string directory)
    {
        var codec = new WpfImageCodec();
        var dialogs = new RegionalDialogs(directory);
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService());
        AddRegionalFixture(model, codec, directory);
        var window = new StarTrailStudio.App.MainWindow { DataContext = model, Width = 1250, Height = 850 };
        window.Show();
        try
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            CheckRegionalSelectors(model, window);
            model.Sky.Polygon = [new(0, 0), new(1d / 3, 0), new(1d / 3, 1), new(0, 1)];
            model.Sky.Feather = 0;
            model.StudioChanged("Sky");
            model.SelectedFrame = model.Frames[^1]; // Reference is deliberately excluded from stacking.
            model.GroundMethod = GroundStackingMethod.SingleFrame;
            model.SkyMethod = GroundStackingMethod.Darken;
            string referencePath = model.ReferenceFramePath;
            model.CometEnabled = true;
            model.Advanced.Gaps = GapMethod.Advanced;
            model.Advanced.SkyNoise.Enabled = true;
            model.Advanced.Improved = true;
            await RunVersionCommandAsync(model.StackCommand);
            Assert(model.ReferenceFramePath == referencePath, "Processing changed the selected original reference.");
            var version = model.SelectedFrame.StackVersion!;
            CheckRegionalVersionSamples(model, codec, version, referencePath);
            model.SkyMethod = GroundStackingMethod.SingleFrame;
            model.GroundMethod = GroundStackingMethod.Darken;
            await RunVersionCommandAsync(model.StackCommand);
            var second = model.SelectedFrame.StackVersion!;
            Assert(model.DisplayFrames.Count(f => f.IsFinalImage) == 2, "Regional restacking overwrote the previous version.");
            CheckRegionalVersionSamples(model, codec, second, referencePath);
            await CheckRegionalSaveAsync(model, codec, dialogs, version, second, referencePath);
            await CheckRegionalValidationAsync(model, dialogs);
        }
        finally { window.Close(); await WaitLinearTrailsUiAsync(() => !window.IsVisible); }
    }

    private static void AddRegionalFixture(MainWindowViewModel model, WpfImageCodec codec, string directory)
    {
        var fixtures = RegionalStackingTests.Fixtures().Take(5).ToArray();
        foreach (var image in fixtures)
        {
            string path = Path.Combine(directory, model.Frames.Count + ".tiff");
            codec.EncodeLinear(image, path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 3, PixelHeight = 1 }));
        }
        var reference = new LinearImage(3, 1);
        Array.Fill(reference.Data, .23456789f);
        string referencePath = Path.Combine(directory, "reference.tiff");
        codec.EncodeLinear(reference, referencePath);
        model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = referencePath, PixelWidth = 3, PixelHeight = 1, IsIncluded = false }));
        model.SelectedFrame = model.Frames[1];
    }

    private static void CheckRegionalSelectors(MainWindowViewModel model, Window window)
    {
        foreach (string language in new[] { "es", "en" })
        {
            (language == "es" ? model.SpanishCommand : model.EnglishCommand).Execute(null);
            window.UpdateLayout();
            var sky = Descendants(window).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "SkyStackingMethod");
            var ground = Descendants(window).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "GroundStackingMethod");
            AssertVersionChecks("Regional methods or accessible names are incomplete.", sky.Items.Count == 4, ground.Items.Count == 4, AutomationProperties.GetName(sky) == (language == "es" ? "Cielo" : "Sky"));
            Assert(((ComboBoxItem)sky.Items[3]).ToolTip is string help && help.Length > 30, "Reference method lacks an explanatory tooltip.");
            sky.SelectedIndex = 2;
            ground.SelectedIndex = 3;
            AssertVersionChecks("Selectors did not update independently.", model.SkyMethod == GroundStackingMethod.Darken, model.GroundMethod == GroundStackingMethod.SingleFrame);
            model.IsBusy = true;
            Assert(!sky.IsEnabled && !ground.IsEnabled, "Regional selectors remained enabled during processing.");
            model.IsBusy = false;
        }
        model.SpanishCommand.Execute(null);
    }

    private static void CheckRegionalVersionSamples(MainWindowViewModel model, WpfImageCodec codec, StackVersion version, string referencePath)
    {
        var included = model.Frames.Where(f => f.IsIncluded).Select(f => codec.DecodeLinear(f.FilePath)).ToArray();
        var reference = codec.DecodeLinear(referencePath);
        var mask = SkyMaskRasterizer.Rasterize(model.Sky, 3, 1);
        var expected = LinearStacker.Stack(included.Length, i => included[i], mask, new LinearStackingOptions(false, version.Settings.Stacking.GroundMethod, version.Settings.Stacking.SkyMethod, reference));
        RegionalStackingTests.Near(new LinearImage(version.Width, version.Height, version.Pixels), expected, "Native regional result");
        Assert(version.Settings.Stacking.ReferenceFramePath == referencePath, "Version lost the frozen source photo.");
        Assert(version.Reconstruction is null, "Reconstruction changed a non-Lighten sky result.");
    }

    private static async Task CheckRegionalSaveAsync(MainWindowViewModel model, WpfImageCodec codec, RegionalDialogs dialogs, StackVersion first, StackVersion second, string referencePath)
    {
        await RunVersionCommandAsync(model.ExportCommand);
        CheckLinearTrailsSamples(codec.DecodeLinear(dialogs.Output), new LinearImage(second.Width, second.Height, second.Pixels), "Regional TIFF export");
        await RunVersionCommandAsync(model.SaveProjectCommand);
        var stored = await new ProjectDocumentStore().LoadAsync(dialogs.Project);
        AssertVersionChecks("Project lost regional methods or reference.", stored.Stacking.SkyMethod == GroundStackingMethod.SingleFrame, stored.Stacking.GroundMethod == GroundStackingMethod.Darken, stored.Stacking.ReferenceFramePath == referencePath);
        await model.OpenProjectFileAsync(dialogs.Project);
        Assert(model.ReferenceFramePath == referencePath, "Opening a final version replaced the remembered reference.");
        model.SelectedFrame = model.DisplayFrames.First(f => f.StackVersion?.Id == first.Id);
        await RunVersionCommandAsync(model.ExportCommand);
        CheckLinearTrailsSamples(codec.DecodeLinear(dialogs.Output), new LinearImage(first.Width, first.Height, first.Pixels), "Older regional version TIFF");
        await SaveRegionalEvidenceAsync(model, dialogs, stored);
    }

    private static async Task SaveRegionalEvidenceAsync(MainWindowViewModel model, RegionalDialogs dialogs, ProjectDocument stored)
    {
        string evidence = Path.GetFullPath("artifacts/regional-stacking");
        Directory.CreateDirectory(evidence);
        File.Copy(dialogs.Project, Path.Combine(evidence, "ui-fixture.stproj"), true);
        model.SelectedFrame = model.Frames[1];
        model.RecordUndoCheckpoint();
        model.SkyMethod = GroundStackingMethod.RejectionMean;
        model.RecordUndoCheckpoint();
        model.UndoCommand.Execute(null);
        Assert(model.SkyMethod == GroundStackingMethod.SingleFrame, "Undo lost the sky method.");
        await model.SaveRecoveryNowAsync();
        Assert(stored.StackVersions.Count == 2, "Regional project lost a saved version.");
    }

    private static async Task CheckRegionalValidationAsync(MainWindowViewModel model, RegionalDialogs dialogs)
    {
        model.Sky.Polygon.Clear();
        model.Sky.Strokes.Clear();
        int versions = model.DisplayFrames.Count(f => f.IsFinalImage);
        await RunVersionCommandAsync(model.StackCommand);
        Assert(dialogs.Error.Length == 0 && model.Sky.IsDefined && model.DisplayFrames.Count(f => f.IsFinalImage) == versions + 1, "Missing mask was not generated automatically.");
        model.Sky.Polygon.Clear();
        model.Sky.Strokes.Clear();
        model.SkyMethod = GroundStackingMethod.SingleFrame;
        model.GroundMethod = GroundStackingMethod.SingleFrame;
        await RunVersionCommandAsync(model.StackCommand);
        Assert(!model.Sky.IsDefined, "Equal methods generated an unnecessary mask.");
        var result = model.SelectedFrame!.StackVersion!;
        var reference = new WpfImageCodec().DecodeLinear(model.ReferenceFramePath);
        RegionalStackingTests.Near(new LinearImage(result.Width, result.Height, result.Pixels), reference, "Both regions use the original without a mask");
    }

    private sealed class RegionalDialogs(string directory) : IDialogService
    {
        public string Error { get; private set; } = "";
        public string Project { get; } = Path.Combine(directory, "regions.stproj");
        public string Output { get; } = Path.Combine(directory, "regions.tiff");
        public string[] SelectImages() => [];
        public string? SelectFolder() => null;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => Project;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => new(Output, ImageExportFormat.Tiff, 90);
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => Error = message;
    }
}
