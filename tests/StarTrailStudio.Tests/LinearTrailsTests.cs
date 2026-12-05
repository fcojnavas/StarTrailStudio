using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.Tests;

internal static partial class Program
{
    private static Task RunLinearTrailsTestsAsync()
    {
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            LoadTestResources(app);
            string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-linear-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
            app.Startup += async (_, _) =>
            {
                try
                {
                    await CheckDefaultTrailsPrecisionAsync(directory);
                    await CheckLinearTrailsWindowAsync(directory);
                    await CheckLinearTrailCorrectionAsync(directory);
                    await CheckLinearTrailsModesAsync(directory);
                    await CheckLinearTrailsAlignmentAsync(directory);
                    await CompareTrailsCostAsync(directory);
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

    private static MainWindowViewModel LinearTrailsModel(LinearTrailsCodec codec, LinearTrailsDialogs dialogs, string directory)
    {
        var model = new MainWindowViewModel(codec, dialogs, new ProjectSessionService(Path.Combine(directory, Guid.NewGuid() + ".stproj")), new ThemeService(), new LanguageService());
        foreach (string path in codec.Paths)
        {
            var metadata = codec.ReadMetadata(path);
            model.Frames.Add(new FrameItemViewModel(new ImageFrame { FilePath = path, PixelWidth = metadata.Width, PixelHeight = metadata.Height }));
        }
        return model;
    }

    private static async Task CheckDefaultTrailsPrecisionAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 3, 2048, 2);
        var dialogs = new LinearTrailsDialogs { Output = Path.Combine(directory, "precise.tiff") };
        var model = LinearTrailsModel(codec, dialogs, directory);
        Assert(!model.Sky.IsDefined && model.Develop.IsNeutral && !model.Advanced.Improved, "Precision fixture must exercise the default stack.");
        var progress = new InlineProgress<StackProgress>(_ => { });
        var preview = await model.GetStackResultAsync(codec.Paths, null, progress, default);
        int reads = codec.LinearReads;
        await ExportLinearTrailsAsync(model, dialogs);
        Assert(codec.LinearReads == reads, "Export repeated the completed linear stack.");
        var expected = LinearTrailsMaximum(codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray());
        var restored = codec.Inner.DecodeLinear(dialogs.Output);
        CheckLinearTrailsSamples(restored, expected, "Default TIFF");
        var classic = await new StackingCoordinator(codec.Inner).StackAsync(codec.Paths, null, null, default);
        int oldLevels = classic.Pixels.Where((_, i) => i % 4 == 2).Distinct().Count();
        int newLevels = restored.Data.Where((_, i) => i % 3 == 0).Distinct().Count();
        Console.WriteLine($"PRECISION: red gradient levels {oldLevels} (classic) -> {newLevels} (default linear TIFF).");
        Assert(restored.Data.Where((_, i) => i % 3 == 0).Distinct().Count() > 1000, "Default stack quantized the 16-bit gradient to 8 bits.");
        Assert(restored.ToPixels().Pixels.SequenceEqual(preview.Pixels), "TIFF and preview disagree.");
        using (var stream = File.OpenRead(dialogs.Output))
        {
            var bitmap = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0];
            Assert(bitmap.Format.BitsPerPixel == 48, "Export is not RGB 16-bit.");
        }
        model.Develop.Exposure = .5;
        await ExportLinearTrailsAsync(model, dialogs);
        Assert(codec.LinearReads == reads, "Final development decoded sources again.");
        CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), BasicDevelop.Apply(expected, model.Develop), "Developed TIFF");
        await CheckLinearTrailsCacheAsync(model, codec, progress);
        Console.WriteLine("PASS: default 16-bit input/stack/export gradient, native dimensions, photo preview, final development and cache.");
    }

    private static async Task ExportLinearTrailsAsync(MainWindowViewModel model, LinearTrailsDialogs dialogs)
    {
        model.ExportCommand.Execute(null);
        var watch = Stopwatch.StartNew();
        while (!model.ExportCommand.CanExecute(null) && watch.Elapsed < TimeSpan.FromSeconds(30)) { await Task.Delay(10); }
        Assert(dialogs.Error.Length == 0 && File.Exists(dialogs.Output) && !model.IsBusy, "TIFF export failed: " + dialogs.Error);
    }


    private static async Task CheckLinearTrailCorrectionAsync(string directory)
    {
        string work = Path.Combine(directory, "correction");
        Directory.CreateDirectory(work);
        var codec = new LinearTrailsCodec(work, 3, 512, 64);
        var inputs = codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray();
        var expected = LinearTrailsMaximum(inputs);
        var contaminated = inputs[1].Copy();
        for (int x = 100; x <= 300; x++) { Array.Fill(contaminated.Data, .6f, (24 * 512 + x) * 3, 3); }
        codec.Inner.EncodeLinear(contaminated, codec.Paths[1]);
        var dialogs = new LinearTrailsDialogs { Output = Path.Combine(work, "clean.tiff") };
        var model = LinearTrailsModel(codec, dialogs, work);
        model.RemoveNonStellarTrails = true;
        model.UseEndpointsAsReferences = false;
        for (int i = 0; i < model.Frames.Count; i++)
        {
            var frame = model.Frames[i].Model;
            frame.TrailsAnalyzed = true;
            frame.TrailPreviousPath = i > 0 ? codec.Paths[i - 1] : null;
            frame.TrailNextPath = i + 1 < codec.Paths.Length ? codec.Paths[i + 1] : null;
        }
        model.Frames[1].Model.Trails.Add(new TrailCandidate { Kind = TrailKind.Aircraft, X1 = 100 / 512d, X2 = 300 / 512d, Y1 = 24 / 64d, Y2 = 24 / 64d, Radius = 2 / 64d });
        await ExportLinearTrailsAsync(model, dialogs);
        CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), expected, "Temporal trail correction TIFF");
        Console.WriteLine("PASS: selected aircraft removed while the 16-bit background samples are retained.");
    }

    private static async Task CheckLinearTrailsWindowAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 2, 512, 64);
        var dialogs = new LinearTrailsDialogs { Output = Path.Combine(directory, "window-export.tiff") };
        var model = LinearTrailsModel(codec, dialogs, directory);
        var window = new StarTrailStudio.App.MainWindow { DataContext = model, Width = 1100, Height = 760 };
        window.Show();
        try
        {
            window.UpdateLayout();
            var stack = Descendants(window).OfType<System.Windows.Controls.Button>().Single(b => ReferenceEquals(b.Command, model.StackCommand));
            var export = Descendants(window).OfType<System.Windows.Controls.Button>().Single(b => ReferenceEquals(b.Command, model.ExportCommand));
            Assert(stack.IsVisible && stack.IsEnabled, "Stack action unavailable in the real window.");
            var peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(stack);
            ((System.Windows.Automation.Provider.IInvokeProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)).Invoke();
            await WaitLinearTrailsUiAsync(() => !model.IsBusy && model.DisplayFrames.Any(f => f.IsFinalImage));
            Assert(dialogs.Error.Length == 0 && model.PreviewPixelWidth == 512 && export.IsEnabled, "Real window did not publish the native stack.");
            peer = new System.Windows.Automation.Peers.ButtonAutomationPeer(export);
            ((System.Windows.Automation.Provider.IInvokeProvider)peer.GetPattern(System.Windows.Automation.Peers.PatternInterface.Invoke)).Invoke();
            await WaitLinearTrailsUiAsync(() => !model.IsBusy && File.Exists(dialogs.Output));
            CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), LinearTrailsMaximum(codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray()), "WPF Stack/Export");
            Console.WriteLine("PASS: real WPF window Stack and Export actions invoked through automation peers; TIFF samples verified.");
        }
        finally
        {
            window.Close();
            await WaitLinearTrailsUiAsync(() => !window.IsVisible);
        }
    }

    private static async Task WaitLinearTrailsUiAsync(Func<bool> ready)
    {
        var watch = Stopwatch.StartNew();
        while (!ready() && watch.Elapsed < TimeSpan.FromSeconds(15)) { await Task.Delay(10); }
        Assert(ready(), "Timed out waiting for the isolated WPF workflow.");
    }

    private static async Task CheckLinearTrailsCacheAsync(MainWindowViewModel model, LinearTrailsCodec codec, IProgress<StackProgress> progress)
    {
        File.SetLastWriteTimeUtc(codec.Paths[0], File.GetLastWriteTimeUtc(codec.Paths[0]).AddSeconds(10));
        int reads = codec.LinearReads;
        await model.GetStackResultAsync(codec.Paths, null, progress, default);
        Assert(codec.LinearReads > reads, "Modified source reused the old linear master.");
        using var cancellation = new CancellationTokenSource();
        await cancellation.CancelAsync();
        bool stopped = false;
        try { await model.GetStackResultAsync(codec.Paths, null, progress, cancellation.Token); }
        catch (OperationCanceledException) { stopped = true; }
        Assert(stopped, "Cached linear master ignored cancellation.");
        codec.OnRead = () =>
        {
            codec.OnRead = null;
            File.SetLastWriteTimeUtc(codec.Paths[0], File.GetLastWriteTimeUtc(codec.Paths[0]).AddSeconds(10));
        };
        model.CometLength = 51;
        bool refused = false;
        try { await model.GetStackResultAsync(codec.Paths, null, progress, default); }
        catch (IOException ex) { refused = ex.Message == "Las imágenes originales han cambiado durante el apilado. Vuelve a apilar."; }
        Assert(refused, "A source change during stacking was accepted.");
        await model.GetStackResultAsync(codec.Paths, null, progress, default);
        using var duringRender = new CancellationTokenSource();
        model.CometLength = 52;
        stopped = false;
        try
        {
            await model.GetStackResultAsync(codec.Paths, null, new InlineProgress<StackProgress>(p => { if (p.Preview is not null) { duringRender.Cancel(); } }), duringRender.Token);
        }
        catch (OperationCanceledException) { stopped = true; }
        reads = codec.LinearReads;
        await model.GetStackResultAsync(codec.Paths, null, progress, default);
        Assert(stopped && codec.LinearReads > reads, "Cancelled partial stack was reused.");
    }

    private static LinearImage LinearTrailsMaximum(LinearImage[] inputs, int[]? indices = null, bool comet = false, bool both = false)
    {
        indices ??= Enumerable.Range(0, inputs.Length).ToArray();
        var expected = new LinearImage(inputs[0].Width, inputs[0].Height);
        for (int f = 0; f < indices.Length; f++)
        {
            float weight = comet ? (float)CometFade.Weight(f, indices.Length, 50, both) : 1;
            for (int i = 0; i < expected.Data.Length; i++) { expected.Data[i] = Math.Max(expected.Data[i], inputs[indices[f]].Data[i] * weight); }
        }
        return expected;
    }

    private static void CheckLinearTrailsSamples(LinearImage actual, LinearImage expected, string context)
    {
        Assert(actual.Width == expected.Width && actual.Height == expected.Height, context + ": native dimensions changed.");
        double error = actual.Data.Zip(expected.Data, (a, b) => Math.Abs(a - b)).Max();
        // Export rounds to the nearest 16-bit sRGB code; the linear step grows near white.
        Assert(error < 3e-5, $"{context}: linear RGB error {error:G6} exceeds 16-bit export quantization.");
    }

    private static async Task CheckLinearTrailsModesAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 5, 128, 16, trails: true);
        var originals = await Task.WhenAll(codec.Paths.Select(path => File.ReadAllBytesAsync(path)));
        var inputs = codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray();
        foreach (var (reverse, both) in from reverse in new[] { false, true } from both in new[] { false, true } select (reverse, both))
        {
                var dialogs = new LinearTrailsDialogs { Output = Path.Combine(directory, $"comet-{reverse}-{both}.tiff") };
                var model = LinearTrailsModel(codec, dialogs, directory);
                model.CometEnabled = true;
                model.CometLength = 50;
                model.CometBothEnds = both;
                model.ReverseOrder = reverse;
                model.RemoveNonStellarTrails = true;
                foreach (var frame in model.Frames)
                {
                    int i = model.Frames.IndexOf(frame);
                    frame.Model.TrailsAnalyzed = true;
                    frame.Model.TrailPreviousPath = i > 0 ? codec.Paths[i - 1] : null;
                    frame.Model.TrailNextPath = i + 1 < codec.Paths.Length ? codec.Paths[i + 1] : null;
                }
                await ExportLinearTrailsAsync(model, dialogs);
                int[] indices = reverse ? [3, 2, 1] : [1, 2, 3];
                CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), LinearTrailsMaximum(inputs, indices, true, both), "Comet/reference endpoints");
                Assert(!model.Sky.IsDefined, "Compatibility mask was persisted into the project.");
        }
        await CheckLinearTrailsCumulativeAsync(codec, directory);
        await CheckLegacyLinearGapAsync(directory);
        for (int i = 0; i < codec.Paths.Length; i++) { Assert((await File.ReadAllBytesAsync(codec.Paths[i])).SequenceEqual(originals[i]), "A source image was modified."); }
        Console.WriteLine("PASS: comet without a mask, both ends, reverse order, reference-only endpoints, cumulative output and legacy gaps.");
    }

    private static async Task CheckLinearTrailsCumulativeAsync(LinearTrailsCodec codec, string directory)
    {
        var dialogs = new LinearTrailsDialogs();
        var model = LinearTrailsModel(codec, dialogs, directory);
        model.CumulativeEnabled = true;
        model.CumulativeDirectory = directory;
        model.CumulativeEvery = 2;
        model.ReverseOrder = true;
        model.StackCommand.Execute(null);
        while (!model.StackCommand.CanExecute(null)) { await Task.Delay(10); }
        Assert(dialogs.Error.Length == 0, "Cumulative linear stack failed: " + dialogs.Error);
        string folder = Directory.GetDirectories(directory, "StarTrail_*").Single();
        var outputs = Directory.GetFiles(folder, "*.png").Order().ToArray();
        Assert(outputs.Length == 3, "Cumulative interval or final output changed.");
        var inputs = codec.Paths.Select(p => codec.Inner.DecodeLinear(p)).ToArray();
        for (int i = 0; i < outputs.Length; i++)
        {
            int count = Math.Min(codec.Paths.Length, (i + 1) * 2);
            var expected = LinearTrailsMaximum(inputs, Enumerable.Range(codec.Paths.Length - count, count).Reverse().ToArray()).ToPixels();
            Assert(codec.Inner.Decode(outputs[i]).Pixels.SequenceEqual(expected.Pixels), "Cumulative frame differs from its known prefix.");
        }
    }

    private static async Task CheckLegacyLinearGapAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 2, 2400, 24, trails: true);
        var dialogs = new LinearTrailsDialogs { Output = Path.Combine(directory, "gaps.tiff") };
        var model = LinearTrailsModel(codec, dialogs, directory);
        model.FillGaps = true;
        await ExportLinearTrailsAsync(model, dialogs);
        var actual = codec.Inner.DecodeLinear(dialogs.Output);
        int middle = (12 * 2400 + 13) * 3;
        Assert(actual.Data[middle] > .05, "Legacy gap filling without a sky mask did not reconstruct the known gap.");
        Assert(!model.Sky.IsDefined, "Gap compatibility mask altered project settings.");
    }

    [System.Diagnostics.CodeAnalysis.SuppressMessage("Security", "S2245", Justification = "Fixed-seed image texture is deterministic test data.")]
    private static async Task CheckLinearTrailsAlignmentAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 2, 256, 160);
        var random = new Random(124);
        var source = new PixelBuffer(256, 160, new byte[256 * 160 * 4]);
        for (int p = 0; p < 256 * 160; p++)
        {
            byte value = (byte)random.Next(30, 180);
            for (int c = 0; c < 3; c++) { source.Pixels[p * 4 + c] = value; }
            source.Pixels[p * 4 + 3] = 255;
        }
        codec.Inner.Encode(source, codec.Paths[0]);
        codec.Inner.Encode(FrameAlignment.Translate(source, new FrameShift(-3, 2)), codec.Paths[1]);
        var dialogs = new LinearTrailsDialogs { Output = Path.Combine(directory, "aligned.tiff") };
        var model = LinearTrailsModel(codec, dialogs, directory);
        model.AlignFrames = true;
        model.CropToCommonArea = true;
        await ExportLinearTrailsAsync(model, dialogs);
        var first = codec.Inner.DecodeLinear(codec.Paths[0]);
        var expected = new LinearImage(253, 158);
        for (int y = 0; y < expected.Height; y++) { Array.Copy(first.Data, ((y + 2) * 256) * 3, expected.Data, y * 253 * 3, 253 * 3); }
        CheckLinearTrailsSamples(codec.Inner.DecodeLinear(dialogs.Output), expected, "Aligned/cropped TIFF");
        Console.WriteLine("PASS: linear default routing preserves known camera translation, common crop and pixel positions.");
    }

    private static async Task CompareTrailsCostAsync(string directory)
    {
        var codec = new LinearTrailsCodec(directory, 6, 1280, 720);
        var model = LinearTrailsModel(codec, new LinearTrailsDialogs(), directory);
        var coordinator = new StackingCoordinator(codec.Inner);
        var progress = new InlineProgress<StackProgress>(_ => { });
        await coordinator.StackAsync(codec.Paths, null, progress, default);
        await model.GetStackResultAsync(codec.Paths, null, progress, default);
        long allocated = GC.GetTotalAllocatedBytes();
        var watch = Stopwatch.StartNew();
        await coordinator.StackAsync(codec.Paths, null, progress, default);
        double oldMs = watch.Elapsed.TotalMilliseconds;
        long oldBytes = GC.GetTotalAllocatedBytes() - allocated;
        model.CometLength = 51; // Invalidate the completed result; comet remains disabled.
        allocated = GC.GetTotalAllocatedBytes();
        watch.Restart();
        await model.GetStackResultAsync(codec.Paths, null, progress, default);
        double newMs = watch.Elapsed.TotalMilliseconds;
        long newBytes = GC.GetTotalAllocatedBytes() - allocated;
        Console.WriteLine($"COST 6 x 1280x720 TIFF: old 8-bit {oldMs:F1} ms / {oldBytes / 1048576d:F1} MiB allocated; linear {newMs:F1} ms / {newBytes / 1048576d:F1} MiB allocated (not peak RAM).");
    }

    private sealed class LinearTrailsDialogs : IDialogService
    {
        public string Output { get; set; } = "";
        public string Error { get; private set; } = "";
        public string[] SelectImages() => [];
        public string? SelectFolder() => null;
        public string? SelectProjectToOpen() => null;
        public string? SelectProjectToSave(string projectName) => null;
        public ExportOptions? SelectExportOptions(IReadOnlyList<string> includedPaths) => new(Output, ImageExportFormat.Tiff, 90);
        public bool ConfirmNewProject() => true;
        public void ShowError(string message) => Error = message;
    }

    private sealed class LinearTrailsCodec : IImageCodec
    {
        public WpfImageCodec Inner { get; } = new();
        public string[] Paths { get; }
        public int LinearReads { get; private set; }
        public Action? OnRead { get; set; }
        public LinearTrailsCodec(string directory, int count, int width, int height, bool trails = false)
        {
            Paths = Enumerable.Range(0, count).Select(i => Path.Combine(directory, $"input-{width}-{height}-{i}.tiff")).ToArray();
            for (int f = 0; f < count; f++)
            {
                Inner.EncodeLinear(CreateFixture(width, height, f, trails), Paths[f]);
            }
        }
        private static LinearImage CreateFixture(int width, int height, int frame, bool trails)
        {
            var image = new LinearImage(width, height);
            for (int i = 0; i < image.Data.Length; i++) { image.Data[i] = trails ? .01f : LinearImage.ToLinear((10000 + i / 3 % width + frame * 7 + i % 3 * 300) / 65535d); }
            if (!trails) { return image; }
            for (int x = 4; x <= 22; x++)
            {
                if (x < 12 || x > 14) { Array.Fill(image.Data, .6f, (12 * width + x) * 3, 3); }
            }
            Array.Fill(image.Data, .8f, (3 * width + 30 + frame * 15) * 3, 3);
            return image;
        }
        public ImageMetadata ReadMetadata(string path) => Inner.ReadMetadata(path);
        public LinearImage DecodeLinear(string path, int? maximum = null) { LinearReads++; OnRead?.Invoke(); return Inner.DecodeLinear(path, maximum); }
        public PixelBuffer Decode(string path, int? maxDimension = null) => Inner.Decode(path, maxDimension);
        public PixelBuffer DecodePreview(string path, int maximum = 2200) => Inner.DecodePreview(path, maximum);
        public BitmapSource ToBitmapSource(PixelBuffer buffer) => Inner.ToBitmapSource(buffer);
        public void Encode(PixelBuffer buffer, string path, int jpegQuality = 90) => Inner.Encode(buffer, path, jpegQuality);
        public void EncodeLinear(LinearImage image, string path, int quality = 90) => Inner.EncodeLinear(image, path, quality);
    }
}
