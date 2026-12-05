using System.IO;
using System.Windows;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunPriorityProjectTestsAsync(bool interactive)
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-priority-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try
                {
                    if (interactive)
                    {
                        await ShowPriorityUiAsync(app, directory);
                        return;
                    }
                    await CheckProjectProtectionAsync(directory);
                    await CheckPriorityBindingsAsync(directory);
                    completion.SetResult();
                }
                catch (Exception ex) { completion.TrySetException(ex); }
                finally { if (!interactive) { app.Shutdown(); } }
            };
            try { app.Run(); }
            finally { Directory.Delete(directory, true); }
            completion.TrySetResult();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return completion.Task;
    }

    private static MainWindowViewModel PriorityModel(IDialogService dialogs, string directory) =>
        new(new WpfImageCodec(), dialogs, new ProjectSessionService(Path.Combine(directory, "recovery.stproj")),
            new ThemeService(), new LanguageService());

    private static async Task CheckProjectProtectionAsync(string directory)
    {
        var dialogs = new ProtectionDialogs { SavePath = Path.Combine(directory, "saved.stproj") };
        var model = PriorityModel(dialogs, directory);
        Assert(!model.HasUnsavedChanges, "Empty project starts dirty.");
        model.Timelapse.Exposure = .5;
        model.RecordUndoCheckpoint();
        Assert(model.HasUnsavedChanges && model.WindowTitle.Contains('*'), "Edits do not mark the project dirty.");
        await model.SaveRecoveryNowAsync();
        string recovery = Path.Combine(directory, "recovery.stproj");
        Assert(File.Exists(recovery), "Edited project was not autosaved.");
        Assert(!await model.RequestCloseAsync(), "Cancel closed a modified project.");
        Assert(File.Exists(recovery), "Cancel deleted recovery.");
        dialogs.Choice = UnsavedProjectChoice.Save;
        dialogs.SavePath = null;
        Assert(!await model.RequestCloseAsync(), "Canceling Save As lost the project.");
        dialogs.SavePath = Path.Combine(directory, "saved.stproj");
        Assert(await model.RequestCloseAsync(), "Saving did not allow closing.");
        Assert(!model.HasUnsavedChanges && File.Exists(dialogs.SavePath) && !File.Exists(recovery), "Saved project state/recovery are inconsistent.");
        model.Timelapse.Exposure = 1.5;
        model.RecordUndoCheckpoint();
        await model.SaveRecoveryNowAsync();
        var loaded = await new ProjectSessionService().LoadAsync(recovery);
        Assert(Math.Abs(loaded.Timelapse.Exposure - 1.5) < 1e-9, "Recovery missed the latest adjustment.");
        model.UndoCommand.Execute(null);
        Assert(!model.HasUnsavedChanges, "Undo to saved state remains dirty.");
        await model.SaveRecoveryNowAsync();
        Assert(!File.Exists(recovery), "Undo retained obsolete recovery.");
        await CheckRecoveryAndReplacementAsync(model, dialogs, directory);
        await CheckAtomicSaveAsync(directory);
    }

    private static async Task CheckRecoveryAndReplacementAsync(MainWindowViewModel model, ProtectionDialogs dialogs, string directory)
    {
        model.Timelapse.Exposure = 2;
        model.RecordUndoCheckpoint();
        await model.SaveRecoveryNowAsync();
        var recoveredDialogs = new ProtectionDialogs { Recover = true };
        var recovered = PriorityModel(recoveredDialogs, directory);
        await recovered.OfferRecoveryAsync();
        Assert(recovered.HasUnsavedChanges && Math.Abs(recovered.Timelapse.Exposure - 2) < 1e-9, "Recovery lost edits or appears saved.");
        recoveredDialogs.Choice = UnsavedProjectChoice.Save;
        Assert(!await recovered.RequestCloseAsync(), "Recovered project overwrote the recovery file instead of requesting Save As.");
        recoveredDialogs.Choice = UnsavedProjectChoice.Discard;
        Assert(await recovered.RequestCloseAsync(), "Discard did not close a recovered project.");
        dialogs.Choice = UnsavedProjectChoice.Cancel;
        await model.OpenProjectFileAsync(Path.Combine(directory, "saved.stproj"));
        Assert(Math.Abs(model.Timelapse.Exposure - 2) < 1e-9, "Canceled open replaced the project.");
        dialogs.Choice = UnsavedProjectChoice.Discard;
        await model.OpenProjectFileAsync(Path.Combine(directory, "saved.stproj"));
        Assert(!model.HasUnsavedChanges && Math.Abs(model.Timelapse.Exposure - .5) < 1e-9, "Opening a project did not establish its saved state.");
        Assert(await model.RequestCloseAsync(), "Clean project could not close.");
    }

    private static async Task CheckAtomicSaveAsync(string directory)
    {
        var store = new StarTrailStudio.Infrastructure.ProjectDocumentStore();
        string path = Path.Combine(directory, "atomic.stproj");
        await store.SaveAsync(new ProjectDocument { Name = "original" }, path);
        byte[] original = await File.ReadAllBytesAsync(path);
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        try
        {
            await store.SaveAsync(new ProjectDocument { Name = "canceled" }, path, cancellation.Token);
            throw new InvalidOperationException("Canceled save succeeded.");
        }
        catch (OperationCanceledException) { Assert(cancellation.IsCancellationRequested, "Unexpected cancellation."); }
        using (var locked = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try
            {
                await store.SaveAsync(new ProjectDocument { Name = "failed" }, path);
                throw new InvalidOperationException("Locked project was overwritten.");
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { Assert(locked.CanRead, "Unexpected lock failure."); }
        }
        Assert((await File.ReadAllBytesAsync(path)).SequenceEqual(original), "Canceled/failed save changed the existing project.");
        Assert(Directory.GetFiles(directory, "*.tmp").Length == 0, "Canceled/failed save left temporary files.");
    }
    private static async Task CheckPriorityBindingsAsync(string directory)
    {
        var model = PriorityModel(new ProtectionDialogs { Choice = UnsavedProjectChoice.Discard }, directory);
        model.IsTimelapse = true;
        var window = new MainWindow { DataContext = model, ShowActivated = false };
        try
        {
            window.Show();
            window.UpdateLayout();
            Descendants(window).OfType<System.Windows.Controls.Expander>().Single(e => Equals(e.Tag, "video-exposure")).IsExpanded = true;
            window.UpdateLayout();
            var checkbox = Descendants(window).OfType<System.Windows.Controls.CheckBox>().Single(c =>
                System.Windows.Automation.AutomationProperties.GetAutomationId(c) == "VideoUsePhotoDevelopment");
            var peer = new System.Windows.Automation.Peers.CheckBoxAutomationPeer(checkbox);
            var toggle = (System.Windows.Automation.Provider.IToggleProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Toggle);
            toggle.Toggle();
            model.RecordUndoCheckpoint();
            Assert(model.Timelapse.UsePhotoDevelopment && model.HasUnsavedChanges && window.Title.Contains('*'),
                "UI toggle, dirty indicator and view model are inconsistent.");
            await Task.Delay(3500);
            var saved = await new ProjectSessionService().LoadAsync(Path.Combine(directory, "recovery.stproj"));
            Assert(saved.Timelapse.UsePhotoDevelopment, "Debounced autosave missed a UI change.");
            model.EnglishCommand.Execute(null);
            window.UpdateLayout();
            checkbox = Descendants(window).OfType<System.Windows.Controls.CheckBox>().Single(c =>
                System.Windows.Automation.AutomationProperties.GetAutomationId(c) == "VideoUsePhotoDevelopment");
            Assert(((System.Windows.Controls.TextBlock)checkbox.Content).Text == "Apply photo development",
                "Photo-development control was not localized.");
            model.SpanishCommand.Execute(null);
            await model.RequestCloseAsync();
        }
        finally { window.Close(); }
    }
    private static async Task ShowPriorityUiAsync(Application app, string directory)
    {
        var model = PriorityModel(new ProtectionDialogs { Choice = UnsavedProjectChoice.Discard }, directory);
        CreatePlaybackFrames(model, new WpfImageCodec(), directory);
        var session = new ProjectSessionService(Path.Combine(directory, "recovery.stproj"));
        string path = Path.Combine(directory, "Priority verification.stproj");
        await session.SaveAsync(model.CreateDocument(), path);
        await model.RequestCloseAsync();
        model = PriorityModel(new DialogService(), directory);
        await model.OpenProjectFileAsync(path);
        model.IsTimelapse = true;
        var window = new MainWindow { DataContext = model };
        app.MainWindow = window;
        window.Closed += (_, _) => app.Shutdown();
        window.Show();
        Console.WriteLine($"UI fixture: {directory}");
    }

    private sealed class ProtectionDialogs : IDialogService
    {
        public UnsavedProjectChoice Choice { get; set; } = UnsavedProjectChoice.Cancel;
        public string? SavePath { get; set; }
        public bool Recover { get; set; }
        public string[] SelectImages() => [];
        public string? SelectFolder() => null;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => SavePath;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => null;
        public bool ConfirmNewProject() => false;
        public UnsavedProjectChoice ConfirmUnsavedChanges() => Choice;
        public bool ConfirmRecovery() => Recover;
        public void ShowError(string message) => throw new InvalidOperationException(message);
    }
}
