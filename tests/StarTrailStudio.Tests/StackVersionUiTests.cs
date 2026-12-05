using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Infrastructure;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task TestStackVersionsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-versions-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try { await CheckStackVersionsAsync(directory); TestRemoveFramesFromStack(); await CompareStackVersionResourcesAsync(directory); completion.SetResult(); }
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

    private static async Task CheckStackVersionsAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 3, 128, 64);
        var dialogs = new StackVersionDialogs(directory);
        var session = new ProjectSessionService(Path.Combine(directory, "recovery.stproj"));
        var model = new MainWindowViewModel(codec, dialogs, session, new ThemeService(), new LanguageService());
        foreach (string path in codec.Paths) { model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = 128, PixelHeight = 64 })); }
        await RunVersionCommandAsync(model.StackCommand);
        var first = model.SelectedFrame!;
        var firstVersion = first.StackVersion!;
        float[] samples = firstVersion.Pixels.ToArray();
        AssertVersionChecks("First stack was not numbered or marked unsaved.", first.FileName == "Imagen final 1", model.HasUnsavedChanges);
        model.CometEnabled = true;
        model.CometLength = 35;
        model.ReverseOrder = true;
        await RunVersionCommandAsync(model.StackCommand);
        var second = model.SelectedFrame!;
        var secondVersion = second.StackVersion!;
        AssertVersionChecks("Second stack overwrote its predecessor.", second.FileName == "Imagen final 2", model.DisplayFrames.Count(f => f.IsFinalImage) == 2);
        AssertVersionChecks("Independent stack pixels were changed or not recomputed.", firstVersion.Pixels.SequenceEqual(samples), !secondVersion.Pixels.SequenceEqual(samples));
        AssertVersionChecks("Per-version settings were not captured.", !firstVersion.Settings.Stacking.CometEnabled, secondVersion.Settings.Stacking.CometEnabled, Numeric.NearlyEqual(secondVersion.Settings.Stacking.CometLength, 35));
        CheckVersionReconstruction(model, first, second);
        model.SelectedFrame = first;
        model.Develop.Exposure = .25;
        model.DevelopChanged();
        model.RecordUndoCheckpoint();
        Assert(secondVersion.Development.Full.Exposure == 0, "Development leaked between versions.");
        model.UndoCommand.Execute(null);
        Assert(firstVersion.Development.Full.Exposure == 0, "Undo did not restore version development.");
        model.GroundMethod = GroundStackingMethod.RejectionMean;
        model.Advanced.Improved = true;
        model.StudioChanged("Advanced.Improved");
        int reads = codec.LinearReads;
        await RunVersionCommandAsync(model.ExportCommand);
        AssertVersionChecks("Export reprocessed sources or created a duplicate version.", codec.LinearReads == reads, model.DisplayFrames.Count(f => f.IsFinalImage) == 2);
        var exported = codec.Inner.DecodeLinear(dialogs.Output);
        CheckLinearTrailsSamples(exported, new StarTrailStudio.Imaging.LinearImage(128, 64, samples), "Archived version TIFF");
        await CheckVersionSaveAndRecoveryAsync(model, codec, dialogs, session, samples, reads, second);

    }

    private static void CheckVersionReconstruction(MainWindowViewModel model, FrameItemViewModel first, FrameItemViewModel second)
    {
        second.StackVersion!.Reconstruction = Enumerable.Repeat(1f, 128 * 64).ToArray();
        model.ShowReconstruction(false, true);
        byte[] pixels = new byte[128 * 64 * 4];
        model.PreviewImage!.CopyPixels(pixels, 128 * 4, 0);
        Assert(pixels.Take(3).SequenceEqual(new byte[] { 30, 180, 255 }), "Reconstruction overlay was not restored for its version.");
        model.SelectedFrame = first;
        model.ShowReconstruction(false, true);
        model.PreviewImage.CopyPixels(pixels, 128 * 4, 0);
        var expected = new StarTrailStudio.Imaging.LinearImage(128, 64, first.StackVersion!.Pixels).ToPixels();
        Assert(pixels.SequenceEqual(expected.Pixels), "Reconstruction overlay leaked into a different version.");
    }

    private static async Task CheckVersionSaveAndRecoveryAsync(MainWindowViewModel model, LinearTrailsCodec codec, StackVersionDialogs dialogs, ProjectSessionService session, float[] samples, int reads, FrameItemViewModel second)
    {
        await RunVersionCommandAsync(model.SaveProjectCommand);
        AssertVersionChecks("Version project did not save cleanly.", !model.HasUnsavedChanges, File.Exists(dialogs.Project));
        var loaded = await new ProjectDocumentStore().LoadAsync(dialogs.Project);
        AssertVersionChecks("Save command lost binary stack payloads.", loaded.StackVersions.Count == 2, loaded.StackVersions[0].Pixels.SequenceEqual(samples));
        model.SelectedFrame = second;
        model.Develop.Exposure = .5;
        model.DevelopChanged();
        model.RecordUndoCheckpoint();
        await model.SaveRecoveryNowAsync();
        var recovered = await session.LoadAsync(session.RecoveryPath);
        AssertVersionChecks("Recovery lost version pixels or development.", recovered.StackVersions.Count == 2, Numeric.NearlyEqual(recovered.StackVersions[1].Development.Full.Exposure, .5), recovered.StackVersions[0].Pixels.SequenceEqual(samples));
        await model.OpenProjectFileAsync(dialogs.Project);
        AssertVersionChecks("Reopening lost version rows or selection.", model.DisplayFrames.Count(f => f.IsFinalImage) == 2, model.SelectedFrame?.FileName == "Imagen final 2", !model.HasUnsavedChanges);
        model.SelectedFrame = model.DisplayFrames.First(f => f.IsFinalImage);
        model.RemoveFramesFromStack(model.Frames.ToArray());
        AssertVersionChecks("Removing inputs discarded saved versions or disabled export.", model.DisplayFrames.Count == 2, model.ExportCommand.CanExecute(null));
        model.SelectedFrame = model.DisplayFrames[0];
        await RunVersionCommandAsync(model.ExportCommand);
        Assert(codec.LinearReads == reads, "Exporting a version without inputs decoded source files.");
        CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), new StarTrailStudio.Imaging.LinearImage(128, 64, samples), "Version without inputs TIFF");
        string evidence = Path.GetFullPath("artifacts/stack-versions");
        Directory.CreateDirectory(evidence);
        File.Copy(dialogs.Project, Path.Combine(evidence, "ui-fixture.stproj"), true);
        Console.WriteLine("PASS: two independent native stacks, immutable linear samples, per-version development/undo, export without recomputation or sources, explicit save, recovery and reopen.");
    }

    private static void AssertVersionChecks(string message, params bool[] conditions) => Assert(conditions.All(value => value), message);

    private static IEnumerable<(string Name, Func<Task> Run)> StackVersionCases() =>
    [
        ("Stack versions preserve exact samples, project compatibility and atomic saves", StackVersionTests.Persistence),
        ("Stack versions retain independent results, exports, recovery and reopening", TestStackVersionsAsync)
    ];

    private static async Task RunVersionCommandAsync(AsyncRelayCommand command)
    {
        Assert(command.CanExecute(null), "Version command is unexpectedly disabled.");
        command.Execute(null);
        var clock = Stopwatch.StartNew();
        while (!command.CanExecute(null) && clock.Elapsed < TimeSpan.FromSeconds(30)) { await Task.Delay(10); }
        Assert(command.CanExecute(null), "Version command timed out.");
    }

    private sealed class ReviewVersionDialogs : IDialogService
    {
        public string[] SelectImages() => [];
        public string? SelectFolder() => null;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => null;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => null;
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => throw new InvalidOperationException(message);
    }

    private sealed class StackVersionDialogs(string directory) : IDialogService
    {
        public string Output { get; } = Path.Combine(directory, "export.tiff");
        public string Project { get; } = Path.Combine(directory, "versions.stproj");
        public string[] SelectImages() => [];
        public string? SelectFolder() => null;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => Project;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => new(Output, ImageExportFormat.Tiff, 90);
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => throw new InvalidOperationException(message);
    }
}
