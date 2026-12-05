using System.IO;
using System.IO.Compression;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Infrastructure;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Tests;

internal static class StackVersionTests
{
    public static async Task Persistence()
    {
        string directory = Path.Combine(Path.GetTempPath(), "stack-versions-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            var store = new ProjectDocumentStore();
            string path = Path.Combine(directory, "project.stproj");
            var project = new ProjectDocument();
            float[] values = [0, .0000001f, .12345679f, 1.234567f, -.03125f, 123.456f];
            project.StackVersions.Add(new StackVersion
            {
                Number = 1, Width = 2, Height = 1, Pixels = values,
                Before = values.Reverse().ToArray(), Reconstruction = [.1f, .9f],
                Settings = new ProjectDocument { Stacking = new() { CometEnabled = true, CometLength = 43 } },
                Development = new() { Full = new() { Exposure = .7 } },
                Region = new() { X = .1, Width = .8 }
            });
            project.StackVersions.Add(new StackVersion { Number = 2, Width = 1, Height = 1, Pixels = [.01f, .02f, .03f] });
            float[] large = Enumerable.Range(0, 173 * 33 * 3).Select(i => i / 131071f).ToArray();
            project.StackVersions.Add(new StackVersion { Number = 3, Width = 173, Height = 33, Pixels = large });
            await store.SaveAsync(project, path);
            var loaded = await store.LoadAsync(path);
            Check(loaded.StackVersions.Count == 3, "Version list lost during save.");
            Check(loaded.StackVersions[2].Pixels.Select(BitConverter.SingleToInt32Bits).SequenceEqual(large.Select(BitConverter.SingleToInt32Bits)), "Samples crossing binary IO chunk boundaries changed.");
            var first = loaded.StackVersions[0];
            Check(first.Pixels.Select(BitConverter.SingleToInt32Bits).SequenceEqual(values.Select(BitConverter.SingleToInt32Bits)), "Linear float samples changed bit patterns.");
            CheckAll("Reconstruction data changed.", first.Before!.SequenceEqual(values.Reverse()), first.Reconstruction!.SequenceEqual(new float[] { .1f, .9f }));
            CheckAll("Version settings or dimensions changed.", first.Width == 2, first.Height == 1, Numeric.NearlyEqual(first.Settings.Stacking.CometLength, 43), first.Settings.Stacking.CometEnabled, Numeric.NearlyEqual(first.Development.Full.Exposure, .7), Numeric.NearlyEqual(first.Region!.X, .1));
            byte[] original = await File.ReadAllBytesAsync(path);
            using var cancellation = new CancellationTokenSource();
            await cancellation.CancelAsync();
            try { await store.SaveAsync(project, path, cancellation.Token); throw new InvalidOperationException("Cancelled save succeeded."); }
            catch (OperationCanceledException) { /* Existing project must remain intact. */ }
            Check((await File.ReadAllBytesAsync(path)).SequenceEqual(original), "Cancellation overwrote the project.");
            project.StackVersions[1].Pixels = [];
            try { await store.SaveAsync(project, path); throw new InvalidOperationException("Invalid payload was saved."); }
            catch (InvalidDataException) { /* Validation must precede replacement. */ }
            CheckAll("Failed save damaged the existing project or left temporary files.", (await File.ReadAllBytesAsync(path)).SequenceEqual(original), Directory.GetFiles(directory, "*.tmp").Length == 0);
            await using (var archive = await ZipFile.OpenAsync(path, ZipArchiveMode.Update)) { archive.GetEntry(first.Id + "/rgb.bin")!.Delete(); }
            try { await store.LoadAsync(path); throw new InvalidOperationException("Missing pixels were accepted."); }
            catch (InvalidDataException) { /* Reject incomplete versions. */ }
            foreach (int version in new[] { 1, 2 })
            {
                await File.WriteAllTextAsync(path, "{\"formatVersion\":" + version + ",\"name\":\"legacy\",\"stacking\":{\"cometLength\":42}}");
                var legacy = await store.LoadAsync(path);
                CheckAll("Legacy project defaults changed.", legacy.StackVersions.Count == 0, Numeric.NearlyEqual(legacy.Stacking.CometLength, 42));
            }
        }
        finally { Directory.Delete(directory, true); }
    }

    private static void CheckAll(string message, params bool[] conditions) => Check(conditions.All(value => value), message);

    private static void Check(bool condition, string message)
    {
        if (!condition) { throw new InvalidOperationException(message); }
    }
}
