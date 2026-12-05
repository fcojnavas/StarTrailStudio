using System.IO;
using System.Reflection;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using StarTrailStudio.App;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static (string Name, Func<Task> Run)[] CorrectionToggleTestCases() =>
    [
        ("Trail correction toggle refreshes visible summary and preserves frame selection", TestCorrectionToggleAsync)
    ];

    private static Task TestCorrectionToggleAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-toggle-" + Guid.NewGuid().ToString("N"));
            try
            {
                SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
                var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                LoadTestResources(app);
                Directory.CreateDirectory(directory);
                var codec = new WpfImageCodec();
                var model = new MainWindowViewModel(codec, new DialogService(), new ProjectSessionService(Path.Combine(directory, "recovery.stproj")), new ThemeService(), new LanguageService(), new AdjustmentPresetStore(Path.Combine(directory, "presets.json")));
                for (int i = 0; i < 8; i++)
                {
                    string path = Path.Combine(directory, i + ".png");
                    codec.Encode(new PixelBuffer(2, 1, [30, 40, 50, 255, 60, 70, 80, 255]), path);
                    model.Frames.Add(new(new ImageFrame { FilePath = path, PixelWidth = 2, PixelHeight = 1 }));
                }
                TestCorrectionToggleNotifications(model);
                TestCorrectionToggleSelection(model);
                app.Shutdown(); completion.SetResult();
            }
            catch (Exception exception) { completion.SetException(exception); }
            finally { if (Directory.Exists(directory)) { Directory.Delete(directory, true); } }
        });
        thread.SetApartmentState(ApartmentState.STA); thread.Start();
        return completion.Task;
    }

    private static void TestCorrectionToggleNotifications(MainWindowViewModel model)
    {
        int summaries = 0;
        model.PropertyChanged += (_, e) => { if (e.PropertyName == nameof(model.TimelapseSummary)) { summaries++; } };
        string frames = JsonSerializer.Serialize(model.CreateDocument().Frames);
        // Seed only the playback signature to test invalidation without generating a video.
#pragma warning disable S3011
        typeof(MainWindowViewModel).GetField("_previewSignature", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(model, "existing-preview");
#pragma warning restore S3011
        model.ResetUndoHistory();
        model.RemoveNonStellarTrails = true;
        Assert(summaries == 0 && !model.PreviewCurrent && model.CanUseEndpointsAsReferences, "Trails toggle must invalidate playback without refreshing the hidden Timelapse summary.");
        model.RecordUndoCheckpoint();
        model.RemoveNonStellarTrails = false;
        Assert(summaries == 0 && !model.CanUseEndpointsAsReferences, "Disabling correction must keep the hidden summary idle and disable references.");
        model.UndoCommand.Execute(null);
        Assert(model.RemoveNonStellarTrails && model.CreateDocument().Stacking.RemoveNonStellarTrails, "Correction toggle must remain undoable and persisted for stacking/export.");
        Assert(JsonSerializer.Serialize(model.CreateDocument().Frames) == frames, "Toggling and undo must not alter image adjustments or trail selection.");
        int before = summaries;
        model.IsTimelapse = true;
        Assert(summaries > before && model.TimelapseSummary.StartsWith($"{6:N0} ", StringComparison.Ordinal), "Entering Timelapse must refresh the current summary and omit only the references.");
        before = summaries; model.RemoveNonStellarTrails = false;
        Assert(summaries > before && model.TimelapseSummary.StartsWith($"{8:N0} ", StringComparison.Ordinal), "Visible summary must update when disabling correction.");
        WaitDevelopPreview(model);
    }

    private static void TestCorrectionToggleSelection(MainWindowViewModel model)
    {
        model.RemoveNonStellarTrails = true;
        model.Timelapse.First = 2; model.Timelapse.Last = 7; model.Timelapse.Step = 2;
        Assert(model.TimelapseSummary.StartsWith($"{3:N0} ", StringComparison.Ordinal), "References must not remove frames from an interior stepped range.");
        model.Timelapse.First = 1; model.Timelapse.Last = 0; model.Timelapse.Step = 3;
        Assert(model.TimelapseSummary.StartsWith($"{2:N0} ", StringComparison.Ordinal), "Only selected boundary frames may be omitted.");
        model.UseEndpointsAsReferences = false;
        Assert(model.TimelapseSummary.StartsWith($"{3:N0} ", StringComparison.Ordinal), "Disabled references must retain the full selected range.");
        model.UseEndpointsAsReferences = true; model.Timelapse.Step = 1;
        for (int i = 3; i < model.Frames.Count; i++) { model.Frames[i].IsIncluded = false; }
        model.Frames[2].Model.State = FrameState.Error;
        Assert(!model.CanUseEndpointsAsReferences && model.TimelapseSummary.StartsWith($"{2:N0} ", StringComparison.Ordinal), "Error and excluded frames must not count toward three available frames.");
        model.Frames[2].Model.State = FrameState.Ready;
        byte[] image = File.ReadAllBytes(model.Frames[2].FilePath);
        File.Delete(model.Frames[2].FilePath);
        Assert(!model.CanUseEndpointsAsReferences, "Missing files must not count as available references.");
        File.WriteAllBytes(model.Frames[2].FilePath, image);
        Assert(model.CanUseEndpointsAsReferences && model.TimelapseSummary.StartsWith($"{1:N0} ", StringComparison.Ordinal), "Reference availability must observe restored files without a stale cache.");
    }
}
