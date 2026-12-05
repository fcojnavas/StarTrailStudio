using System.IO;
using System.Text.Json;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;

/// <summary>One still session: at most 8 GiB on disk, exact float samples, no user files.</summary>
public sealed class StillStackCache : IDisposable
{
    private string? _preparationKey;
    private string? _renderKey, _noiseReportKey;
    private SkyNoiseReductionReport? _noiseReport;
    private readonly string?[] _regionKeys = new string?[2];
    private PreparedFrameCache _regions = new(2L * 1024 * 1024 * 1024);
    public PreparedFrameCache Frames { get; private set; } = new(6L * 1024 * 1024 * 1024);
    public FramePipeline.PreparationState? Preparation { get; set; }

    public void Prepare(string[] paths, ImageFrame[]? corrections, ProjectDocument document, int sequenceCount)
    {
        var developments = document.Frames.ToDictionary(f => f.FilePath, StringComparer.OrdinalIgnoreCase);
        string key = JsonSerializer.Serialize(new
        {
            Files = paths.Select(p =>
            {
                var file = new FileInfo(p);
                var frame = developments[p];
                return new { file.FullName, file.Length, file.LastWriteTimeUtc, frame.Development, frame.DevelopMask };
            }).ToArray(),
            Corrections = corrections,
            document.Sky,
            document.Stacking.AlignFrames,
            document.Advanced.CadenceSeconds,
            sequenceCount
        });
        if (_preparationKey == key) { return; }
        Clear();
        _preparationKey = key;
    }

    public LinearStackingReuse Reuse(ProjectDocument document, string[] paths, int[] indices, CancellationToken token)
    {
        var settings = document.Stacking;
        var ground = settings.GroundMethod ?? (document.Advanced.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);
        bool trails = settings.SkyMethod == GroundStackingMethod.Lighten;
        var shared = JsonSerializer.Serialize(new
        {
            Preparation = _preparationKey,
            Indices = indices,
            document.Advanced.LightPollution,
            Photos = paths.Select(p => document.Frames.First(f => string.Equals(f.FilePath, p, StringComparison.OrdinalIgnoreCase)).LightPollution).ToArray(),
            Noise = trails && document.Advanced.SkyNoise.Enabled && document.Advanced.SkyNoise.Strength > 0 ? document.Advanced.SkyNoise : null
        });
        _renderKey = shared;
        string[] keys = [shared + SkyKey(document, ground), shared + MethodKey(ground, settings)];
        return new(zone => ReadRegion(Slot(zone), keys, token), (zone, image) => StoreRegion(Slot(zone), keys, image, token));
    }

    private static string MethodKey(GroundStackingMethod method, StackingSettings settings) => JsonSerializer.Serialize(new
    {
        Method = method,
        Reference = method == GroundStackingMethod.SingleFrame ? settings.ReferenceFramePath : null
    });

    private static string SkyKey(ProjectDocument document, GroundStackingMethod ground)
    {
        var settings = document.Stacking;
        bool trails = settings.SkyMethod == GroundStackingMethod.Lighten;
        bool comet = trails && settings.CometEnabled;
        if (!trails || !comet && !document.Advanced.Improved) { return MethodKey(settings.SkyMethod, settings); }
        return MethodKey(settings.SkyMethod, settings) + JsonSerializer.Serialize(new
        {
            Improved = trails && document.Advanced.Improved,
            // Legacy Lighten applies comet weighting through the soft mask before blending.
            MaskedWeights = trails && !document.Advanced.Improved && ground != GroundStackingMethod.SingleFrame,
            Comet = comet,
            Length = comet ? settings.CometLength : 0,
            BothEnds = comet && settings.CometBothEnds
        });
    }

    private static int Slot(LinearStackingZone zone) => zone == LinearStackingZone.Sky ? 0 : 1;

    public SkyNoiseReductionReport? PreserveNoiseReport(SkyNoiseReductionReport? report, bool reusable)
    {
        if (report is null || !reusable) { return report; }
        if (report.Frames.Count == 0) { return _noiseReportKey == _renderKey ? _noiseReport : report; }
        _noiseReport = report;
        _noiseReportKey = _renderKey;
        return report;
    }

    private LinearImage? ReadRegion(int slot, string[] keys, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_regionKeys[slot] == keys[slot]) { return _regions.Read(slot, token); }
        int other = 1 - slot;
        return _regionKeys[other] == keys[slot] ? _regions.Read(other, token) : null;
    }

    private void StoreRegion(int slot, string[] keys, LinearImage image, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (_regionKeys[slot] != keys[slot]) { _regions.Remove(slot); }
        _regions.Store(slot, image, token);
        _regionKeys[slot] = _regions.Contains(slot) ? keys[slot] : null;
    }

    public void Clear()
    {
        Frames.Dispose();
        _regions.Dispose();
        Frames = new(6L * 1024 * 1024 * 1024);
        _regions = new(2L * 1024 * 1024 * 1024);
        Array.Clear(_regionKeys);
        Preparation = null;
        _preparationKey = null;
        _renderKey = _noiseReportKey = null;
        _noiseReport = null;
    }

    public void Dispose()
    {
        Frames.Dispose();
        _regions.Dispose();
        Preparation = null;
        _preparationKey = null;
        _renderKey = _noiseReportKey = null;
        _noiseReport = null;
        Array.Clear(_regionKeys);
    }
}
