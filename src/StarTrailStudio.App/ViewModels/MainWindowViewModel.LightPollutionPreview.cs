using System.IO;
using System.Text.Json;
using StarTrailStudio.App.Services;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    private LinearImage? _pollutionReference, _pollutionStackPreview;
    private SkyMask? _pollutionAutomaticMask;
    private LightPollutionCorrection? _pollutionCorrection;
    private string? _pollutionReferenceKey, _pollutionCorrectionKey;
    private CancellationTokenSource? _pollutionPreviewCancellation;

    private void ApplyPhotoLightPollution(LinearImage image, FrameItemViewModel selected)
    {
        var settings = JsonSerializer.Deserialize<LightPollutionSettings>(JsonSerializer.Serialize(PollutionSettings(IsTimelapse)))!;
        if (!settings.Enabled || IsEditingLightPollutionMask) { return; }
        string path = PollutionReferenceFrame(selected).FilePath;
        var referenceFrame = Frames.First(f => f.FilePath == path);
        var file = new FileInfo(path);
        string key = path + "|" + file.Length + "|" + file.LastWriteTimeUtc.Ticks + JsonSerializer.Serialize(new { referenceFrame.Model.Development, Mask = PhotoDevelopMask(referenceFrame) });
        if (_pollutionReference is null || key != _pollutionReferenceKey)
        {
            _pollutionReference = RegionalDevelop.Apply(_codec.DecodeLinear(path, 1200), referenceFrame.Model.Development, PhotoDevelopMask(referenceFrame), CancellationToken.None);
            _pollutionReferenceKey = key;
            _pollutionAutomaticMask = null;
            _pollutionCorrectionKey = null;
        }
        string correctionKey = key + JsonSerializer.Serialize(settings);
        if (_pollutionCorrection is null || correctionKey != _pollutionCorrectionKey)
        {
            if (!settings.Mask.IsDefined)
            {
                _pollutionAutomaticMask ??= AutomaticSkyMask.Detect(_pollutionReference, CancellationToken.None);
                var mask = CopyDevelopMask(_pollutionAutomaticMask);
                mask.Feather = settings.Mask.Feather;
                settings.Mask = mask;
            }
            _pollutionCorrection = new LightPollutionCorrection(_pollutionReference, settings, CancellationToken.None);
            _pollutionCorrectionKey = correctionKey;
        }
        _pollutionCorrection.Apply(image, CancellationToken.None);
    }

    private bool CanUsePollutionStackPreview(FrameItemViewModel selected) => _pollutionStackPreview is { } preview && (!IsActualSize || preview.Width == selected.Model.PixelWidth);

    private Task<LinearImage?> FinalDevelopPreviewSourceAsync(FrameItemViewModel selected)
    {
        if (SelectedStackVersion is not null)
        {
            LinearImage? image = SelectedStackSource;
            if (!IsActualSize && image is not null) { image = ResizeDevelopSource(image); }
            return Task.FromResult(image);
        }
        return IsActualSize && _linearFinal is not null && !CanUsePollutionStackPreview(selected) ? Task.FromResult<LinearImage?>(_linearFinal) : DevelopSourceAsync();
    }

    private void RefreshPollutionForSettings(string? path)
    {
        if (path?.StartsWith(IsTimelapse ? "Timelapse.Processing.LightPollution" : "Advanced.LightPollution", StringComparison.Ordinal) == true) { QueueLightPollutionPreview(); }
    }

    private void QueueLightPollutionPreview()
    {
        ++_previewRequest;
        _nativePreviewCache = null;
        _pollutionStackPreview = null;
        _pollutionPreviewCancellation?.Cancel();
        if (IsBusy || EditingDevelopMask is not null) { return; }
        _ = RefreshLightPollutionPreviewAsync();
    }

    internal async Task RefreshLightPollutionPreviewAsync()
    {
        if (SelectedStackVersion is not null) { return; }
        if (SelectedFrame is not { IsFinalImage: true } selected)
        {
            await RefreshDevelopPreviewAsync();
            return;
        }
        int request = ++_developRequest;
        if (_pollutionPreviewCancellation is { } previous) { await previous.CancelAsync(); }
        using var cancellation = new CancellationTokenSource();
        _pollutionPreviewCancellation = cancellation;
        try
        {
            await Task.Delay(180, cancellation.Token);
            if (!DevelopRequestCurrent(request, selected)) { return; }
            var document = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(CreateDocument()))!;
            if (IsTimelapse) { document.Advanced.LightPollution = document.Timelapse.Processing.LightPollution; }
            await _previewDecodeGate.WaitAsync(cancellation.Token);
            (LinearImage Image, ImageRegion? Region, System.Windows.Media.Imaging.BitmapSource Bitmap) result;
            try
            {
                result = await Task.Run(() =>
                {
                    var stack = RenderPollutionStackPreview(document, cancellation.Token);
                    var bitmap = _codec.ToBitmapSource(RegionalDevelop.Apply(stack.Image, document.GetDevelopment(), document.Sky, cancellation.Token, stack.Region).ToPixels());
                    return (stack.Image, stack.Region, bitmap);
                }, cancellation.Token);
            }
            finally { _previewDecodeGate.Release(); }
            if (!DevelopRequestCurrent(request, selected)) { return; }
            _pollutionStackPreview = result.Image;
            _finalDevelopRegion = result.Region;
            _finalImage = result.Bitmap;
            PreviewImage = _finalImage;
            _showingStackPreview = true;
        }
        catch (OperationCanceledException) { /* A newer edit superseded this preview. */ }
        catch (Exception ex) { if (request == _developRequest) { StatusText = ex.Message; } }
        finally { if (ReferenceEquals(_pollutionPreviewCancellation, cancellation)) { _pollutionPreviewCancellation = null; } }
    }

    private (LinearImage Image, ImageRegion? Region) RenderPollutionStackPreview(ProjectDocument document, CancellationToken token)
    {
        string[] paths = document.Frames.Where(f => f.IsIncluded).Select(f => f.FilePath).ToArray();
        var developments = document.Frames.ToDictionary(f => f.FilePath, StringComparer.OrdinalIgnoreCase);
        ImageFrame[]? corrections = document.Stacking.RemoveNonStellarTrails ? paths.Select(p => developments[p]).ToArray() : null;
        var pipeline = new FramePipeline(_codec, paths, corrections, new(document.Stacking.AlignFrames, IsActualSize ? null : 1600, document.Advanced.CadenceSeconds), token);
        pipeline.DevelopFrame = (i, image) => DevelopPipelineFrame(image, developments[paths[i]], document.Sky, pipeline, i, token);
        if (document.Stacking.FillGaps && document.Advanced.Gaps == GapMethod.Off) { document.Advanced.Gaps = GapMethod.Conservative; }
        var renderer = new SequenceRenderer(pipeline, document.Advanced, document.Sky, token, paths.Select(p => IsTimelapse ? developments[p].TimelapseLightPollution : developments[p].LightPollution).ToArray(), document.Stacking.GroundMethod);
        var settings = new TimelapseSettings { Mode = TimelapseMode.Accumulative, Height = 0, Reverse = document.Stacking.ReverseOrder, Comet = document.Stacking.CometEnabled };
        SelectStillFrames(paths, settings, out int[] indices);
        var result = renderer.Render(indices, indices.Length - 1, settings, true, document.Stacking.CometBothEnds, document.Stacking.CometLength);
        return (renderer.Output(result, settings, document.Stacking.CropToCommonArea, false), document.Stacking.CropToCommonArea ? pipeline.Common : null);
    }
}
