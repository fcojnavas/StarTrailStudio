using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunGroundStackingTestsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-ground-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try
                {
                    CheckGroundSamples();
                    CheckGroundConstraints();
                    CompareGroundCost();
                    await CheckGroundPersistenceAsync(directory);
                    await CheckGroundWindowAsync(directory);
                    completion.SetResult();
                }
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

    private static LinearImage[] GroundFixtures()
    {
        return Enumerable.Range(0, 10).Select(f =>
        {
            var image = new LinearImage(5, 1);
            var values = new float[] {
                .1f + f * .04f, .05f + f * .02f, .03f,
                .12f + (f % 9 - 4) * .002f, .09f + (f % 9 - 4) * .0015f, .06f + (f % 9 - 4) * .001f,
                .12f + (f % 9 - 4) * .002f, .09f + (f % 9 - 4) * .0015f, .06f + (f % 9 - 4) * .001f,
                .9f, .2f, .1f,
                f == 0 ? .05f : .2f, f == 0 ? .5f : .1f, f == 0 ? .2f : .6f };
            values.CopyTo(image.Data, 0);
            if (f == 9) { for (int i = 3; i < 9; i++) { image.Data[i] += .5f; } }
            return image;
        }).ToArray();
    }

    private static void CheckGroundSamples()
    {
        var images = GroundFixtures();
        var originals = images.Select(i => i.Data.ToArray()).ToArray();
        float[] mask = [1, 0, .5f, 0, 0];
        foreach (bool improved in new[] { false, true })
        {
            foreach (var method in Enum.GetValues<GroundStackingMethod>().Where(m => m != GroundStackingMethod.SingleFrame))
            {
                CheckGroundCombination(images, mask, improved, method);
            }
        }
        Assert(images.Select((image, i) => image.Data.SequenceEqual(originals[i])).All(equal => equal), "Ground processing modified source images.");
        var mean = LinearStacker.Stack(images.Length, i => images[i], mask, new LinearStackingOptions(false, GroundStackingMethod.RejectionMean));
        float rawMean = images.Average(image => image.Data[3]);
        Assert(Math.Abs(mean.Data[3] - .12f) < Math.Abs(rawMean - .12f) / 10, "Transient illumination was not rejected.");
        Console.WriteLine("PASS: known RGB samples, transient illumination rejection, persistent defect limitation, unchanged sky/comet, feathering and final progress for all six combinations.");
    }

    private static void CheckGroundCombination(LinearImage[] images, float[] mask, bool improved, GroundStackingMethod method)
    {
        var previews = new List<float[]>();
        double Weight(int f) => .5 + f / 20d;
        var result = LinearStacker.Stack(images.Length, i => images[i], mask, new LinearStackingOptions(improved, method), Weight,
            progress: (_, image) => previews.Add(image.Data.ToArray()));
        var referenceMask = improved ? Enumerable.Repeat(1f, mask.Length).ToArray() : mask;
        var sky = LinearStacker.Stack(images.Length, i => images[i], referenceMask, improved, Weight);
        var ground = method switch
        {
            GroundStackingMethod.Lighten => images[^1].Data[3..6],
            GroundStackingMethod.Darken => images[0].Data[3..6],
            _ => new float[] { .12f, .09f, .06f }
        };
        for (int c = 0; c < 3; c++)
        {
            GroundNear(result.Data[c], sky.Data[c], "Sky changed with ground method");
            GroundNear(result.Data[3 + c], ground[c], "Incorrect ground sample");
            // Lighten retains the existing full-frame maximum, including its weighted feather.
            float boundary = method == GroundStackingMethod.Lighten && !improved ? sky.Data[6 + c] : sky.Data[6 + c] * .5f + ground[c] * .5f;
            GroundNear(result.Data[6 + c], boundary, "Mask feather seam");
            GroundNear(result.Data[9 + c], images[0].Data[9 + c], "Persistent defect unexpectedly removed");
        }
        Assert(previews.Count == images.Length && previews[^1].SequenceEqual(result.Data), "Final progress differs from exported master.");
        if (method == GroundStackingMethod.Darken)
        {
            Assert(result.Data[12..15].SequenceEqual(images[1].Data[12..15]), "Darken mixed RGB channels from different frames.");
        }
    }

    private static void GroundNear(float actual, float expected, string message) =>
        Assert(Math.Abs(actual - expected) < 2e-6, message + ": " + actual + " != " + expected);

    private static void CheckGroundConstraints()
    {
        foreach (var method in new[] { GroundStackingMethod.RejectionMean, GroundStackingMethod.Darken })
        {
            bool refused = false;
            try { LinearStacker.Stack(1, _ => new LinearImage(2, 1), null, new LinearStackingOptions(false, method)); }
            catch (InvalidOperationException) { refused = true; }
            Assert(refused, "A ground method silently ran without a sky mask.");
            using var cancelled = new CancellationTokenSource();
            int completed = 0;
            bool stopped = false;
            try
            {
                LinearStacker.Stack(3, _ => new LinearImage(2, 1), [1, 0], new LinearStackingOptions(false, method), token: cancelled.Token,
                    progress: (_, _) => { completed++; cancelled.Cancel(); });
            }
            catch (OperationCanceledException) { stopped = true; }
            Assert(stopped && completed == 1, "Cancellation continued publishing ground results.");
        }
        Console.WriteLine("PASS: sky mask requirement and cancellation.");
    }

    private static void CompareGroundCost()
    {
        var images = Enumerable.Range(0, 6).Select(f =>
        {
            var image = new LinearImage(1280, 720);
            Array.Fill(image.Data, .05f + f * .001f);
            return image;
        }).ToArray();
        var mask = Enumerable.Range(0, 1280 * 720).Select(p => p / 1280 < 360 ? 1f : 0f).ToArray();
        foreach (var method in Enum.GetValues<GroundStackingMethod>())
        {
            LinearStacker.Stack(6, i => images[i], mask, new LinearStackingOptions(false, method));
            long allocated = GC.GetTotalAllocatedBytes();
            var watch = Stopwatch.StartNew();
            LinearStacker.Stack(6, i => images[i], mask, new LinearStackingOptions(false, method));
            Console.WriteLine($"COST 6 x 1280x720 prepared RGB float, {method}: {watch.Elapsed.TotalMilliseconds:F1} ms, {(GC.GetTotalAllocatedBytes() - allocated) / 1048576d:F1} MiB allocated (not peak RAM).");
        }
    }

    private static async Task CheckGroundPersistenceAsync(string directory)
    {
        var store = new ProjectDocumentStore();
        foreach (var method in Enum.GetValues<GroundStackingMethod>())
        {
            string path = Path.Combine(directory, method + ".stproj");
            await store.SaveAsync(new() { Stacking = new() { GroundMethod = method } }, path);
            var loaded = await store.LoadAsync(path);
            Assert(loaded.Stacking.GroundMethod == method, "Project lost the ground method.");
        }
        foreach (bool improved in new[] { false, true })
        {
            string path = Path.Combine(directory, "legacy-" + improved + ".stproj");
            await store.SaveAsync(new() { Advanced = new() { Improved = improved } }, path);
            string json = await File.ReadAllTextAsync(path);
            await File.WriteAllTextAsync(path, json.Replace("\"groundMethod\": null,", ""));
            var codec = new LinearTrailsCodec(directory, 1, 8, 2);
            var model = LinearTrailsModel(codec, new LinearTrailsDialogs(), directory);
            await model.OpenProjectFileAsync(path);
            Assert(model.GroundMethod == (improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten), "Legacy project foreground changed.");
        }
        Console.WriteLine("PASS: project round-trip and compatibility with both legacy stacking modes.");
    }

    private static async Task CheckGroundWindowAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 10, 64, 32);
        var images = GroundFixtures();
        for (int f = 0; f < images.Length; f++)
        {
            var image = new LinearImage(64, 32);
            for (int p = 0; p < 64 * 32; p++)
            {
                int source = p / 64 < 16 ? 0 : 3;
                for (int c = 0; c < 3; c++) { image.Data[p * 3 + c] = images[f].Data[source + c]; }
            }
            codec.EncodeLinear(image, codec.Paths[f]);
        }
        var dialogs = new LinearTrailsDialogs { Output = Path.Combine(directory, "ground-result.tiff") };
        var model = LinearTrailsModel(codec, dialogs, directory);
        model.Sky.Polygon = [new(0, 0), new(1, 0), new(1, .5), new(0, .5)];
        model.Sky.Feather = 0;
        model.ResetUndoHistory();
        var window = new StarTrailStudio.App.MainWindow { DataContext = model, Width = 1100, Height = 760 };
        window.Show();
        try
        {
            window.UpdateLayout();
            var combo = Descendants(window).OfType<ComboBox>().Single(c => AutomationProperties.GetAutomationId(c) == "GroundStackingMethod");
            Assert(combo.Items.Count == 4 && combo.SelectedIndex == 0 && combo.IsEnabled, "Ground selector is missing or incorrectly initialized.");
            var peer = new ComboBoxAutomationPeer(combo);
            Assert(peer.GetName() == "Suelo", "Spanish accessible label missing.");
            var mean = (ComboBoxItem)combo.Items[1];
            ((IExpandCollapseProvider)peer.GetPattern(PatternInterface.ExpandCollapse)).Expand();
            var itemPeer = peer.GetChildren().Single(p => p.GetName() == "Promedio con rechazo");
            ((ISelectionItemProvider)itemPeer.GetPattern(PatternInterface.SelectionItem)).Select();
            Assert(model.GroundMethod == GroundStackingMethod.RejectionMean, "UI selection did not update the stack.");
            model.RecordUndoCheckpoint();
            model.UndoCommand.Execute(null);
            Assert(model.GroundMethod == GroundStackingMethod.Lighten && combo.SelectedIndex == 0, "Undo did not restore ground selection.");
            model.EnglishCommand.Execute(null);
            Assert(peer.GetName() == "Ground" && mean.Content.ToString() == "Mean with rejection", "English labels were not updated.");
            model.SpanishCommand.Execute(null);
            combo.SelectedIndex = 1;
            var progress = new InlineProgress<StackProgress>(_ => { });
            await model.GetStackResultAsync(codec.Paths, null, progress, default);
            await ExportLinearTrailsAsync(model, dialogs);
            var output = codec.Inner.DecodeLinear(dialogs.Output);
            var decoded = codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray();
            var mask = SkyMaskRasterizer.Rasterize(model.Sky, 64, 32);
            var expected = LinearStacker.Stack(10, i => decoded[i], mask, new LinearStackingOptions(false, GroundStackingMethod.RejectionMean));
            CheckLinearTrailsSamples(output, expected, "Ground mean TIFF");
            int reads = codec.LinearReads;
            combo.SelectedIndex = 2;
            await model.GetStackResultAsync(codec.Paths, null, progress, default);
            Assert(codec.LinearReads > reads, "Changing ground method reused a stale master.");
            await ExportLinearTrailsAsync(model, dialogs);
            expected = LinearStacker.Stack(10, i => decoded[i], mask, new LinearStackingOptions(false, GroundStackingMethod.Darken));
            CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), expected, "Ground darken TIFF");
            var pipeline = new FramePipeline(codec, codec.Paths, null, new(false, null, 30), default);
            var renderer = new SequenceRenderer(pipeline, new(), model.Sky, default, groundMethod: GroundStackingMethod.Darken);
            var time = new TimelapseSettings { Mode = TimelapseMode.Accumulative, Height = 0 };
            var video = renderer.Render(Enumerable.Range(0, 10).ToArray(), 9, time);
            CheckLinearTrailsSamples(video, LinearTrailsMaximum(decoded), "Timelapse remains independent");
            model.IsBusy = true;
            Assert(!combo.IsEnabled, "Ground selector remained enabled during processing.");
            model.IsBusy = false;
            Console.WriteLine("PASS: real WPF selector via AutomationPeer, ES/EN, undo, TIFF samples, cache invalidation, busy state and independent Timelapse.");
        }
        finally
        {
            window.Close();
            await WaitLinearTrailsUiAsync(() => !window.IsVisible);
        }
    }
}
