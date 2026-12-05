using System.IO;
using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.App.Services;

public sealed record StackSettings(bool CometEnabled, double CometLength, bool CometBothEnds, bool AlignFrames, bool CropToCommonArea, bool FillGaps, bool ReverseOrder = false, bool UseEndpointsAsReferences = false);
// A single completed native-resolution result. No partial or cancelled work is cached.
public sealed class StackResultCache
{
    private string? _key;
    private PixelBuffer? _result;
    public void Clear()
    {
        _key = null;
        _result = null;
    }

    public async Task<PixelBuffer> GetOrCreateAsync(IReadOnlyList<string> paths, IReadOnlyList<ImageFrame>? corrections, StackSettings settings, Func<Task<PixelBuffer>> render, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        string key = Key(paths, corrections, settings);
        if (_key == key && _result is not null)
        {
            return _result;
        }

        Clear();
        PixelBuffer result = await render();
        token.ThrowIfCancellationRequested();
        if (key != Key(paths, corrections, settings))
        {
            throw new IOException("The source images changed during stacking. Stack again.");
        }

        _key = key;
        _result = result;
        return result;
    }

    private static string Key(IReadOnlyList<string> paths, IReadOnlyList<ImageFrame>? corrections, StackSettings settings) => JsonSerializer.Serialize(new
    {
        Files = paths.Select(path =>
    {
        var file = new FileInfo(path);
        return new
        {
            file.FullName,
            file.Length,
            file.LastWriteTimeUtc
        };
    }).ToArray(),
        Corrections = corrections?.Select(f => new { f.FilePath, f.TrailsAnalyzed, f.TrailPreviousPath, f.TrailNextPath, Trails = (f.Trails.Any(t => t.Kind == TrailKind.Star && t.IsEnabled) ? f.Trails : f.Trails.Where(t => t.IsEnabled)).ToArray() }).ToArray(),
        Settings = settings
    });
}
