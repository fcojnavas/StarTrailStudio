using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class TimelapseExportTests
{
    public static Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var codec = new WpfImageCodec();
            string[] paths = Enumerable.Range(0, 3).Select(i => Path.Combine(directory, $"source-{i}.tiff")).ToArray();
            for (int i = 0; i < paths.Length; i++)
            {
                var image = new LinearImage(64, 48);
                Array.Fill(image.Data, .04f * (i + 1));
                codec.EncodeLinear(image, paths[i]);
            }
            var originals = paths.Select(File.ReadAllBytes).ToArray();
            var document = new ProjectDocument();
            document.Timelapse.Height = 0;
            document.Timelapse.Reverse = true;
            VerifyFormats(codec, paths, document, directory);
            VerifyProgress(codec, paths, document, directory);
            VerifyCancellation(codec, paths, document, directory);
            VerifyWriteFailure(codec, paths, document, directory);
            for (int i = 0; i < paths.Length; i++)
            {
                Check(File.ReadAllBytes(paths[i]).SequenceEqual(originals[i]), "Export changed an original.");
            }
        }
        finally
        {
            Directory.Delete(directory, true);
        }
        return Task.CompletedTask;
    }

    private static TimelapseExportService Create(WpfImageCodec codec, string[] paths, ProjectDocument document, string kind, string output, CancellationToken token = default, Action<TimelapseProgress>? progress = null) =>
        new(codec, new(paths, null, document, document.Timelapse.Select(paths.Length), kind, output), new InlineProgress<TimelapseProgress>(progress ?? (_ => { })), token);

    private static void VerifyFormats(WpfImageCodec codec, string[] paths, ProjectDocument document, string directory)
    {
        foreach (string format in new[] { "png", "jpg", "tiff" })
        {
            string output = Path.Combine(directory, format);
            var curves = Create(codec, paths, document, format, output).Run();
            Check(Directory.GetFiles(output).Length == 3 && curves.Original.Length == 3, "Wrong exported frame count.");
            var first = codec.DecodeLinear(Path.Combine(output, $"000000.{format}"));
            var last = codec.DecodeLinear(Path.Combine(output, $"000002.{format}"));
            Check(first.Width == 64 && first.Height == 48, "Sequence changed native dimensions.");
            Check(first.Data[0] > last.Data[0] + .05, "Reverse order was lost during export.");
        }
    }

    private static void VerifyCancellation(WpfImageCodec codec, string[] paths, ProjectDocument document, string directory)
    {
        using var cancel = new CancellationTokenSource();
        string output = Path.Combine(directory, "cancel");
        bool canceled = false;
        try
        {
            Create(codec, paths, document, "png", output, cancel.Token, update =>
            {
                if (update.Work == TimelapseWork.Rendering && update.Done > 0)
                {
                    cancel.Cancel();
                }
            }).Run();
        }
        catch (OperationCanceledException)
        {
            canceled = true;
        }
        Check(canceled && Directory.GetFiles(output).Select(Path.GetFileName).SequenceEqual(new[] { "000000.png" }), "Cancellation must preserve only completed frames.");
    }

    private static void VerifyProgress(WpfImageCodec codec, string[] paths, ProjectDocument document, string directory)
    {
        foreach (bool deflicker in new[] { false, true })
        {
            foreach (string kind in new[] { "preview", "png", "jpg", "tiff", "mp4" })
            {
                document.Timelapse.Deflicker = deflicker;
                string output = Path.Combine(directory, $"progress-{kind}-{deflicker}" + (kind == "mp4" ? ".mp4" : ""));
                var updates = new List<TimelapseProgress>();
                Create(codec, paths, document, kind, output, progress: updates.Add).Run();
                CheckProgress(updates, deflicker, paths[^1]);
            }
        }
        document.Timelapse.Deflicker = false;
    }

    private static void CheckProgress(List<TimelapseProgress> updates, bool deflicker, string firstPath)
    {
        int phases = deflicker ? 4 : 3;
        Check(updates[0].Work == TimelapseWork.Preparing && updates[0].Phase == 1, "Progress must begin before preparation.");
        Check(updates.All(p => p.Phases == phases) && updates.Select(p => p.Phase).Distinct().SequenceEqual(Enumerable.Range(1, phases)), "Progress skipped phases or changed the phase total.");
        Check(updates.Any(p => p.Work == TimelapseWork.Analyzing) == deflicker, "Analysis must only be a phase when deflicker is enabled.");
        var rendered = updates.Where(p => p.Work == TimelapseWork.Rendering && p.Done > 0).ToArray();
        Check(rendered.All(p => p.Total == 3) && rendered[^1].Done == 3 && rendered[0].CurrentPath == firstPath, "Rendering progress lost the output total or reversed source identity.");
        Check(updates[^1].Work == TimelapseWork.Finishing && updates[^1].Phase == phases && updates[^1].Done == 1, "Export must report finalization after writing outputs.");
    }

    private static void VerifyWriteFailure(WpfImageCodec codec, string[] paths, ProjectDocument document, string directory)
    {
        string output = Path.Combine(directory, "failure");
        Directory.CreateDirectory(output);
        string existing = Path.Combine(output, "000000.png");
        File.WriteAllText(existing, "existing output");
        bool failed = false;
        try
        {
            Create(codec, paths, document, "png", output).Run();
        }
        catch (IOException)
        {
            failed = true;
        }
        Check(failed && Directory.GetFiles(output).Length == 1 && File.ReadAllText(existing) == "existing output", "Failed export left a partial frame or overwrote existing output.");
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new InvalidOperationException(message);
        }
    }
}
