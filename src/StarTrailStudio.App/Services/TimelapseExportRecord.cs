using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace StarTrailStudio.App.Services;

public static class TimelapseExportRecord
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static void Save(TimelapseExportRequest request, int width, int height, CancellationToken token)
    {
        string path = request.Output + ".export.json";
        string temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            int frameCount = new Core.Models.TimelapseTimeline(request.Document.Timelapse, request.Indices.Length).FrameCount;
            var record = new
            {
                FormatVersion = 1,
                ApplicationVersion = typeof(TimelapseExportRecord).Assembly.GetName().Version?.ToString(),
                CompletedAt = DateTimeOffset.UtcNow,
                request.Kind, Width = width, Height = height,
                request.Document.Timelapse.Fps,
                FrameCount = frameCount,
                DurationSeconds = frameCount / (double)request.Document.Timelapse.Fps,
                Inputs = request.Indices.Select(i => request.Paths[i]).ToArray(),
                request.Indices, request.Corrections, request.Document
            };
            token.ThrowIfCancellationRequested();
            File.WriteAllText(temporary, JsonSerializer.Serialize(record, Options));
            token.ThrowIfCancellationRequested();
            File.Move(temporary, path, true);
        }
        finally
        {
            if (File.Exists(temporary)) { File.Delete(temporary); }
        }
    }
}
