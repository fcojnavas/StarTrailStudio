using System.Text.Json;
using System.IO;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private readonly List<FrameItemViewModel> _stackVersions = [];
    private StackVersion? SelectedStackVersion => SelectedFrame?.StackVersion;
    private DevelopLayers FinalDevelopment => SelectedStackVersion?.Development ?? _finalDevelopment;
    private SkyMask FinalMask => SelectedStackVersion?.Mask ?? Sky;
    private ImageRegion? FinalRegion => SelectedStackVersion is { } version ? version.Region : _finalDevelopRegion;
    private LinearImage? SelectedStackSource => SelectedStackVersion is { } version ? new(version.Width, version.Height, version.Pixels) : _linearFinal;

    private static float[]? MatchingStackSamples(LinearImage? source, PixelBuffer result) => source is not null && source.Width == result.Width && source.Height == result.Height ? source.Data : null;

    private StackVersion CaptureStackVersion(PixelBuffer result)
    {
        var settings = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(CreateDocument()))!;
        settings.StackVersions.Clear();
        return new StackVersion
        {
            Number = _stackVersions.Count == 0 ? 1 : _stackVersions.Max(f => f.StackVersion!.Number) + 1,
            Width = result.Width, Height = result.Height,
            Pixels = MatchingStackSamples(_linearFinal, result) ?? LinearImage.FromPixels(result).Data,
            Before = MatchingStackSamples(_linearBefore, result),
            Reconstruction = _reconstructed?.Length == result.Width * result.Height ? _reconstructed : null,
            Settings = settings,
            Development = JsonSerializer.Deserialize<DevelopLayers>(JsonSerializer.Serialize(_finalDevelopment))!,
            Mask = CopyDevelopMask(Sky),
            Region = _finalDevelopRegion is null ? null : JsonSerializer.Deserialize<ImageRegion>(JsonSerializer.Serialize(_finalDevelopRegion))
        };
    }

    private ProjectDocument CreateSavedDocument()
    {
        var snapshot = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(CreateDocument()))!;
        // Pixel arrays are immutable after rendering and shared with the save snapshot.
        for (int i = 0; i < snapshot.StackVersions.Count; i++)
        {
            var source = _stackVersions[i].StackVersion!;
            snapshot.StackVersions[i].Pixels = source.Pixels;
            snapshot.StackVersions[i].Before = source.Before;
            snapshot.StackVersions[i].Reconstruction = source.Reconstruction;
        }
        return snapshot;
    }

    private void LoadStackVersions(ProjectDocument document)
    {
        foreach (var version in document.StackVersions)
        {
            var frame = new FrameItemViewModel(new ImageFrame { FilePath = "", IsIncluded = false, PixelWidth = version.Width, PixelHeight = version.Height }, true) { StackVersion = version };
            _stackVersions.Add(frame);
            DisplayFrames.Add(frame);
        }
        _finalFrame = _stackVersions.LastOrDefault();
    }

    private bool ShouldExportSinglePhoto(string[] paths) => SelectedStackVersion is null && (IsTimelapse || !UsesReferenceFrame) && paths.Length == 1;

    private void SelectOpenedProjectFrame() => SelectedFrame = _finalFrame ?? Frames.FirstOrDefault(frame => File.Exists(frame.FilePath));

    private async Task<PixelBuffer> GetExportStackAsync(string[] paths, IProgress<StackProgress> progress, CancellationToken token)
    {
        if (SelectedStackVersion is not null) { return await Task.Run(() => RenderSelectedStack(token), token); }
        ImageFrame[]? corrections = await PrepareCorrectionsAsync(paths, token);
        ProgressValue = 0;
        StatusText = GetResourceText("Stacking", "Stacking");
        return await GetStackResultAsync(paths, corrections, progress, token);
    }

    private LinearImage? ReconstructionSource(bool before)
    {
        if (SelectedStackVersion is not { } version) { return before ? _linearBefore : _linearFinal; }
        if (before && version.Before is { } original) { return new(version.Width, version.Height, original); }
        return SelectedStackSource;
    }

    private PixelBuffer RenderSelectedStack(CancellationToken token)
    {
        var version = SelectedStackVersion ?? throw new InvalidOperationException("No stack version selected.");
        return RegionalDevelop.Apply(new LinearImage(version.Width, version.Height, version.Pixels), version.Development, version.Mask, token, version.Region).ToPixels();
    }
}
