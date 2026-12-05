using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.Infrastructure;

public sealed class ProjectDocumentStore : IProjectDocumentStore
{
    private const int MaximumMetadataBytes = 64 * 1024 * 1024;
    private const long MaximumPayloadBytes = 8L * 1024 * 1024 * 1024;
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters =
        {
            new JsonStringEnumConverter(JsonNamingPolicy.CamelCase)
        }
    };
    public Task SaveAsync(ProjectDocument project, string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(project);
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return SaveCoreAsync(project, filePath, cancellationToken);
    }

    private static async Task SaveCoreAsync(ProjectDocument project, string filePath, CancellationToken cancellationToken)
    {
        project.ModifiedAt = DateTimeOffset.UtcNow;
        project.FormatVersion = ProjectDocument.CurrentFormatVersion;
        string? directory = Path.GetDirectoryName(Path.GetFullPath(filePath));
        if (directory is not null)
        {
            Directory.CreateDirectory(directory);
        }

        string temporaryPath = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        bool created = false;
        try
        {
            await using (FileStream stream = new(temporaryPath, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                created = true;
                if (project.StackVersions.Count == 0)
                {
                    await JsonSerializer.SerializeAsync(stream, project, SerializerOptions, cancellationToken);
                }
                else
                {
                    await WriteArchiveAsync(stream, project, cancellationToken);
                }
            }
            cancellationToken.ThrowIfCancellationRequested();
            File.Move(temporaryPath, filePath, true);
        }
        finally
        {
            if (created && File.Exists(temporaryPath)) { File.Delete(temporaryPath); }
        }
    }
    public Task<ProjectDocument> LoadAsync(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(filePath);
        return LoadCoreAsync(filePath, cancellationToken);
    }

    private static async Task<ProjectDocument> LoadCoreAsync(string filePath, CancellationToken cancellationToken)
    {
        await using FileStream stream = File.OpenRead(filePath);
        var header = new byte[4];
        int headerLength = await stream.ReadAsync(header, cancellationToken);
        stream.Position = 0;
        ProjectDocument project;
        if (headerLength == 4 && header.AsSpan().SequenceEqual(new byte[] { 0x50, 0x4b, 0x03, 0x04 }))
        {
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
            var entry = archive.GetEntry("project.json") ?? throw new InvalidDataException("Project metadata is missing.");
            await using (var metadata = await entry.OpenAsync(cancellationToken)) { project = await ReadDocumentAsync(metadata, entry.Length, cancellationToken); }
            ValidateArchive(archive, project);
            foreach (var version in project.StackVersions)
            {
                int count = SampleCount(version);
                version.Pixels = await ReadSamplesAsync(archive, version.Id + "/rgb.bin", count, true, cancellationToken) ?? throw new InvalidDataException("Stack pixels are missing.");
                version.Before = await ReadSamplesAsync(archive, version.Id + "/before.bin", count, false, cancellationToken);
                version.Reconstruction = await ReadSamplesAsync(archive, version.Id + "/reconstruction.bin", count / 3, false, cancellationToken);
            }
        }
        else
        {
            project = await ReadDocumentAsync(stream, stream.Length, cancellationToken);
            if (project.StackVersions.Count != 0) { throw new InvalidDataException("Stack image payloads are missing."); }
        }
        return project;
    }

    private static async Task<ProjectDocument> ReadDocumentAsync(Stream stream, long length, CancellationToken cancellationToken)
    {
        if (length is <= 0 or > MaximumMetadataBytes) { throw new InvalidDataException("Project metadata exceeds the supported size."); }
        // Bound actual decompression too: ZIP headers alone are not a trusted size limit.
        var metadata = new byte[(int)length];
        await stream.ReadExactlyAsync(metadata, cancellationToken);
        if (await stream.ReadAsync(new byte[1], cancellationToken) != 0) { throw new InvalidDataException("Invalid project metadata length."); }
        cancellationToken.ThrowIfCancellationRequested();
        ProjectDocument project = JsonSerializer.Deserialize<ProjectDocument>(metadata, SerializerOptions) ?? throw new InvalidDataException("The project file is empty or invalid.");
        if (project.FormatVersion > ProjectDocument.CurrentFormatVersion)
        {
            throw new NotSupportedException("This project was created with a newer version of StarTrail Studio.");
        }

        ProjectDocumentValidation.Validate(project);
        return project;
    }

    private static void ValidateArchive(ZipArchive archive, ProjectDocument project)
    {
        if (project.StackVersions.Select(v => v.Id).Distinct().Count() != project.StackVersions.Count) { throw new InvalidDataException("Duplicate stack version identifiers."); }
        var names = new HashSet<string>(StringComparer.Ordinal) { "project.json" };
        foreach (var version in project.StackVersions)
        {
            int count = SampleCount(version);
            ValidateSampleEntry(archive, version.Id + "/rgb.bin", count, true);
            ValidateSampleEntry(archive, version.Id + "/before.bin", count, false);
            ValidateSampleEntry(archive, version.Id + "/reconstruction.bin", count / 3, false);
            names.Add(version.Id + "/rgb.bin");
            names.Add(version.Id + "/before.bin");
            names.Add(version.Id + "/reconstruction.bin");
        }
        long remaining = Math.Min(MaximumPayloadBytes, GC.GetGCMemoryInfo().TotalAvailableMemoryBytes / 2);
        foreach (var entry in archive.Entries)
        {
            if (!names.Remove(entry.FullName) || entry.Length < 0 || entry.Length > remaining)
            {
                throw new InvalidDataException("Invalid, duplicate or oversized project entry.");
            }
            remaining -= entry.Length;
        }
    }

    private static void ValidateSampleEntry(ZipArchive archive, string name, int count, bool required)
    {
        var entry = archive.GetEntry(name);
        if (entry is null && required) { throw new InvalidDataException("Missing stack image: " + name); }
        if (entry is not null && entry.Length != (long)count * sizeof(float)) { throw new InvalidDataException("Invalid stack image length: " + name); }
    }

    private static async Task WriteArchiveAsync(Stream stream, ProjectDocument project, CancellationToken cancellationToken)
    {
        using var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true);
        await using (var metadata = await archive.CreateEntry("project.json").OpenAsync(cancellationToken))
        {
            await JsonSerializer.SerializeAsync(metadata, project, SerializerOptions, cancellationToken);
        }
        foreach (var version in project.StackVersions)
        {
            int count = SampleCount(version);
            await WriteSamplesAsync(archive, version.Id + "/rgb.bin", version.Pixels, count, cancellationToken);
            if (version.Before is not null) { await WriteSamplesAsync(archive, version.Id + "/before.bin", version.Before, count, cancellationToken); }
            if (version.Reconstruction is not null) { await WriteSamplesAsync(archive, version.Id + "/reconstruction.bin", version.Reconstruction, count / 3, cancellationToken); }
        }
    }

    private static int SampleCount(StackVersion version)
    {
        if (version.Width <= 0 || version.Height <= 0 || version.Number <= 0) { throw new InvalidDataException("Invalid stack dimensions or number."); }
        long count = (long)version.Width * version.Height;
        // Binary IO uses byte offsets and managed buffers, both indexed by Int32.
        if (count > Array.MaxLength / (3 * sizeof(float))) { throw new InvalidDataException("Stack dimensions exceed the supported size."); }
        return (int)count * 3;
    }

    private static async Task WriteSamplesAsync(ZipArchive archive, string name, float[] samples, int count, CancellationToken token)
    {
        if (samples.Length != count) { throw new InvalidDataException("Invalid stack sample count."); }
        await using var stream = await archive.CreateEntry(name, CompressionLevel.Fastest).OpenAsync(token);
        var buffer = new byte[65536];
        for (int offset = 0; offset < samples.Length;)
        {
            token.ThrowIfCancellationRequested();
            int length = Math.Min(buffer.Length / sizeof(float), samples.Length - offset);
            Buffer.BlockCopy(samples, checked(offset * sizeof(float)), buffer, 0, length * sizeof(float));
            await stream.WriteAsync(buffer.AsMemory(0, length * sizeof(float)), token);
            offset += length;
        }
    }

    private static async Task<float[]?> ReadSamplesAsync(ZipArchive archive, string name, int count, bool required, CancellationToken token)
    {
        var entry = archive.GetEntry(name);
        if (entry is null)
        {
            if (required) { throw new InvalidDataException("Missing stack image: " + name); }
            return null;
        }
        if (entry.Length != (long)count * sizeof(float)) { throw new InvalidDataException("Invalid stack image length: " + name); }
        var samples = new float[count];
        var buffer = new byte[65536];
        await using var stream = await entry.OpenAsync(token);
        for (int offset = 0; offset < count;)
        {
            int length = Math.Min(buffer.Length / sizeof(float), count - offset);
            await stream.ReadExactlyAsync(buffer.AsMemory(0, length * sizeof(float)), token);
            Buffer.BlockCopy(buffer, 0, samples, checked(offset * sizeof(float)), length * sizeof(float));
            if (samples.AsSpan(offset, length).ContainsAnyExceptInRange(float.MinValue, float.MaxValue)) { throw new InvalidDataException("Invalid stack samples: " + name); }
            offset += length;
        }
        if (await stream.ReadAsync(buffer.AsMemory(0, 1), token) != 0) { throw new InvalidDataException("Invalid stack image length: " + name); }
        return samples;
    }

}
