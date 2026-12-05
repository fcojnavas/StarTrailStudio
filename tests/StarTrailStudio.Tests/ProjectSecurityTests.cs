using System.Buffers.Binary;
using System.IO;
using System.IO.Compression;
using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Infrastructure;

namespace StarTrailStudio.Tests;

internal static class ProjectSecurityTests
{
    public static IEnumerable<(string Name, Func<Task> Run)> Cases() =>
    [
        ("Security: project readers reject oversized archives and malformed structures", Run),
        ("Security: exports preserve unrelated files and reject invalid formats", ExportSecurityTests.Run)
    ];

    public static async Task Run()
    {
        string directory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-security-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        try
        {
            string path = Path.Combine(directory, "invalid.stproj");
            await CheckNullStructures(path);
            await CheckMetadataLimits(path);
            await CheckArchives(path);
            await CheckPayloadBudget(path);
        }
        finally { Directory.Delete(directory, true); }
    }

    private static async Task CheckNullStructures(string path)
    {
        string[] documents =
        [
            "{\"stacking\":null}", "{\"frames\":null}", "{\"frames\":[null]}", "{\"frames\":[{\"filePath\":null}]}",
            "{\"frames\":[{\"filePath\":\"photo.png\",\"trails\":[null]}]}", "{\"stackVersions\":[null]}",
            "{\"sky\":{\"polygon\":[null]}}", "{\"sky\":{\"strokes\":[null]}}",
            "{\"sky\":{\"strokes\":[{\"points\":[null],\"radius\":0.1,\"erase\":false}]}}",
            "{\"sky\":{\"strokes\":[{}]}}", "{\"sky\":{\"strokes\":[{\"points\":null,\"radius\":0.1,\"erase\":false}]}}",
            "{\"formatVersion\":0}"
        ];
        foreach (string document in documents)
        {
            await File.WriteAllTextAsync(path, document);
            await Reject(path);
        }
    }

    private static async Task CheckMetadataLimits(string path)
    {
        await using (var file = File.Create(path)) { file.SetLength(64L * 1024 * 1024 + 1); }
        await Reject(path);
        await using (var archive = await ZipFile.OpenAsync(path + ".zip", ZipArchiveMode.Create))
        await using (var metadata = await archive.CreateEntry("project.json", CompressionLevel.SmallestSize).OpenAsync())
        {
            byte[] whitespace = Enumerable.Repeat((byte)' ', 65536).ToArray();
            await metadata.WriteAsync("{}"u8.ToArray());
            for (int i = 0; i < 1024; i++) { await metadata.WriteAsync(whitespace); }
        }
        await Reject(path + ".zip");
    }

    private static async Task CheckArchives(string path)
    {
        var version = new StackVersion { Number = 1, Width = 1, Height = 1, Pixels = [.125f, .5f, 2] };
        var document = new ProjectDocument { StackVersions = [version] };
        var store = new ProjectDocumentStore();
        await store.SaveAsync(document, path);
        await using (var archive = await ZipFile.OpenAsync(path, ZipArchiveMode.Update)) { archive.CreateEntry("project.json"); }
        await Reject(path);
        await store.SaveAsync(document, path);
        await using (var archive = await ZipFile.OpenAsync(path, ZipArchiveMode.Update)) { archive.CreateEntry("../unrelated.bin"); }
        await Reject(path);
        foreach (float invalid in new[] { float.NaN, float.PositiveInfinity, float.NegativeInfinity })
        {
            version.Pixels[1] = invalid;
            await store.SaveAsync(document, path);
            await Reject(path);
        }
        await File.WriteAllTextAsync(path, "{\"stackVersions\":[{\"width\":2147483647,\"height\":2147483647,\"number\":1}]}");
        await using (var archive = await ZipFile.OpenAsync(path + ".dimensions", ZipArchiveMode.Create))
        await using (var metadata = await archive.CreateEntry("project.json").OpenAsync()) { await metadata.WriteAsync(await File.ReadAllBytesAsync(path)); }
        await Reject(path + ".dimensions");
    }

    private static async Task CheckPayloadBudget(string path)
    {
        // Only central-directory sizes are huge. The test must reject before allocating samples.
        var document = new ProjectDocument();
        for (int i = 0; i < 8; i++) { document.StackVersions.Add(new StackVersion { Number = i + 1, Width = 100000, Height = 1000 }); }
        File.Delete(path);
        await using (var archive = await ZipFile.OpenAsync(path, ZipArchiveMode.Create))
        {
            await using (var metadata = await archive.CreateEntry("project.json").OpenAsync())
            {
                await JsonSerializer.SerializeAsync(metadata, document, new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase });
            }
            foreach (var version in document.StackVersions) { archive.CreateEntry(version.Id + "/rgb.bin"); }
        }
        byte[] bytes = await File.ReadAllBytesAsync(path);
        PatchPayloadLengths(bytes);
        await File.WriteAllBytesAsync(path, bytes);
        await Reject(path);
    }

    private static void PatchPayloadLengths(byte[] bytes)
    {
        int i = 0;
        while (i <= bytes.Length - 46)
        {
            if (BinaryPrimitives.ReadUInt32LittleEndian(bytes.AsSpan(i)) != 0x02014b50) { i++; continue; }
            int nameLength = BinaryPrimitives.ReadUInt16LittleEndian(bytes.AsSpan(i + 28));
            string name = System.Text.Encoding.UTF8.GetString(bytes, i + 46, nameLength);
            if (name.EndsWith("/rgb.bin", StringComparison.Ordinal))
            {
                BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(i + 24), 1200000000);
            }
            i += 46 + nameLength;
        }
    }

    private static async Task Reject(string path)
    {
        try { await new ProjectDocumentStore().LoadAsync(path); }
        catch (Exception ex) when (ex is InvalidDataException or JsonException) { return; }
        throw new InvalidOperationException("Malformed or oversized project was accepted: " + path);
    }
}
