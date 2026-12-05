using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.App.Services;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.ViewModels;

public sealed partial class MainWindowViewModel
{
    public TimelapseSettings Timelapse { get; private set; } = new();
    public AdvancedSettings Advanced { get; private set; } = new();
    public SkyMask Sky { get; private set; } = new();
    public string StudioLanguage => _languageService.CurrentLanguage;

    private ClippingPreviewMode _histogramClipping;
    public ClippingPreviewMode HistogramClipping
    {
        get => _histogramClipping;
        set => SetProperty(ref _histogramClipping, value);
    }

    private bool _isTimelapse;
    public bool IsTimelapse
    {
        get => _isTimelapse;
        set
        {
            if (SetProperty(ref _isTimelapse, value))
            {
                if (IsEditingLightPollutionMask) { CancelDevelopSelection(); }
                OnPropertyChanged(nameof(ActiveLightPollution));
                QueueLightPollutionPreview();
                OnPropertyChanged(nameof(TimelapseSummary));
                NotifyCommandStates();
            }
        }
    }

    private LinearImage? _linearFinal, _linearBefore;
    private string? _linearSignature;
    private readonly StillStackCache _stillStackCache = new();
    public void ClearStillStackCache() => _stillStackCache.Clear();
    private float[]? _reconstructed;
    private string? _previewDirectory, _previewSignature;
    private int _videoPosition, _videoCount;
    private TimelapseTimeline? _videoTimeline;
    public bool TimelapseHasTrails => Timelapse.Mode != TimelapseMode.Normal;
    public bool TimelapseIsAccumulative => Timelapse.Mode == TimelapseMode.Accumulative;
    public bool CanAdjustVideoComet => TimelapseHasTrails && Timelapse.Comet;
    public bool VideoCometProportional => Timelapse.CometTail == CometTailMode.Proportional;
    public bool VideoCometFixed => Timelapse.CometTail == CometTailMode.Fixed;

    public void JumpToVideoGrowth(double fraction)
    {
        if (!CanPlayVideo || _videoTimeline is null) { return; }
        VideoPosition = _videoTimeline.IntroFrames + (int)Math.Round((_videoTimeline.GrowthFrames - 1) * Math.Clamp(fraction, 0, 1));
    }
    private BitmapSource? _videoPreview;
    private readonly Dictionary<int, BitmapSource> _playbackFrames = [];
    public BitmapSource? VideoPreview { get => _videoPreview; private set => SetProperty(ref _videoPreview, value); }

    public int VideoCount
    {
        get => _videoCount;
        private set
        {
            SetProperty(ref _videoCount, value);
            OnPropertyChanged(nameof(VideoMaximum));
        }
    }

    public int VideoMaximum => Math.Max(0, VideoCount - 1);

    public int VideoPosition
    {
        get => _videoPosition;
        set
        {
            if (SetProperty(ref _videoPosition, Math.Clamp(value, 0, VideoMaximum)))
            {
                LoadVideoFrame();
            }
        }
    }

    private double[] _originalCurve = [], _correctedCurve = [];
    public PointCollection OriginalCurve => Curve(_originalCurve);
    public PointCollection CorrectedCurve => Curve(_correctedCurve);

    private PointCollection Curve(double[] values)
    {
        double min = _originalCurve.Length > 0 ? _originalCurve.Min() - .1 : 0, max = _originalCurve.Length > 0 ? _originalCurve.Max() + .1 : 1;
        return new(values.Select((v, i) => new Point(i * 280d / Math.Max(1, values.Length - 1), 70 - (v - min) / (max - min) * 70)));
    }

    public string TimelapseSummary
    {
        get
        {
            try
            {
                int count = GetIncludedPaths().Length;
                bool references = RemoveNonStellarTrails && UseEndpointsAsReferences && count >= 3;
                int n = Timelapse.Select(count).Count(i => !references || i > 0 && i + 1 < count);
                n = new TimelapseTimeline(Timelapse, n).FrameCount;
                string ready = StudioLanguage == "es" ? "Vista actualizada" : "Preview current";
                string stale = StudioLanguage == "es" ? "Regenerar previsualización" : "Regenerate preview";
                return $"{n:N0} {(StudioLanguage == "es" ? "fotogramas" : "frames")} · {n / (double)Timelapse.Fps:0.00} s · " + (PreviewCurrent ? ready : stale);
            }
            catch (ArgumentException)
            {
                return StudioLanguage == "es" ? "Revisa los ajustes" : "Check settings";
            }
        }
    }

    public bool PreviewCurrent => _previewSignature is not null;
    public bool CanGenerateVideo
    {
        get
        {
            if (IsBusy || HasMixedIncludedDimensions) { return false; }
            string[] paths = GetIncludedPaths();
            if (paths.Length == 0) { return false; }
            try
            {
                SelectVideoFrames("preview", paths, Timelapse, out _);
                return true;
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }
    }
    public AsyncRelayCommand GenerateTimelapsePreviewCommand { get; }
    public bool CanProcessTimelapse => IsTimelapse && CanGenerateVideo;
    public AsyncRelayCommand ExportTimelapseMp4Command { get; }
    public AsyncRelayCommand ExportTimelapsePngCommand { get; }
    public AsyncRelayCommand ExportTimelapseJpegCommand { get; }
    public AsyncRelayCommand ExportTimelapseTiffCommand { get; }
    private AsyncRelayCommand CreateTimelapseCommand(string kind) => new(() => GenerateVideoAsync(kind), () => IsTimelapse && CanGenerateVideo && (kind != "mp4" || Timelapse.Height != 0));
    private void NotifyTimelapseCommands()
    {
        OnPropertyChanged(nameof(CanProcessTimelapse));
        foreach (var command in new[] { GenerateTimelapsePreviewCommand, ExportTimelapseMp4Command, ExportTimelapsePngCommand, ExportTimelapseJpegCommand, ExportTimelapseTiffCommand }) { command.NotifyCanExecuteChanged(); }
    }
    public bool CanPlayVideo => !IsBusy && PreviewCurrent && VideoCount > 0;

    public bool ValidateVideoPreview()
    {
        if (_previewSignature != StudioSignature())
        {
            InvalidateVideoPreview();
        }

        return PreviewCurrent;
    }

    private void InvalidateVideoPreview()
    {
        _previewSignature = null;
        OnPropertyChanged(nameof(CanPlayVideo));
        // The mode setter refreshes the summary when its tab becomes visible.
        if (IsTimelapse) { OnPropertyChanged(nameof(TimelapseSummary)); }
    }

    private string InputSignature() => JsonSerializer.Serialize(new { AlignFrames, CropToCommonArea, RemoveNonStellarTrails, UseEndpointsAsReferences, Reference = RegionalReferenceSignature(), Frames = Frames.Where(f => f.IsIncluded).Select(f => new { f.Model, Length = File.Exists(f.FilePath) ? new FileInfo(f.FilePath).Length : 0, Modified = File.Exists(f.FilePath) ? File.GetLastWriteTimeUtc(f.FilePath).Ticks : 0 }) });
    private string StudioSignature() => InputSignature() + JsonSerializer.Serialize(new { Timelapse, Sky });
    public void StudioChanged(string? path = null)
    {
        if (path?.StartsWith("ActiveLightPollution.", StringComparison.Ordinal) == true) { LightPollutionChanged(); return; }
        StudioSettingsChanged(path);
    }

    private void StudioSettingsChanged(string? path)
    {
        QueueUndoCheckpoint();
        OnPropertyChanged(nameof(CanGenerateVideo));
        NotifyTimelapseCommands();
        foreach (string property in new[] { nameof(TimelapseHasTrails), nameof(TimelapseIsAccumulative), nameof(CanAdjustVideoComet), nameof(VideoCometProportional), nameof(VideoCometFixed) }) { OnPropertyChanged(property); }
        NotifyRegionalStacking();
        NotifySettingsIndicators();
        if (path?.StartsWith("Develop.", StringComparison.Ordinal) == true)
        {
            if (path == "Develop.WhiteBalance") { DevelopWhiteBalanceChanged(); }
            DevelopChanged();
            return;
        }
        if (path?.StartsWith("Advanced.", StringComparison.Ordinal) != true)
        {
            _previewSignature = null;
            OnPropertyChanged(nameof(CanPlayVideo));
        }

        if (path?.StartsWith("Timelapse.", StringComparison.Ordinal) != true)
        {
            ++_developRequest;
            _pollutionStackPreview = null;
            _pollutionPreviewCancellation?.Cancel();
            _linearFinal = null;
            _linearBefore = null;
            _reconstructed = null;
        }

        RefreshPollutionForSettings(path);
        OnPropertyChanged(nameof(TimelapseSummary));
    }

    private void LoadStudio(ProjectDocument document)
    {
        ClearStillStackCache();
        StoreSkyNoiseReport(null, [], []);
        NotifySkyNoiseReport();
        ResetPhotoSynchronization();
        ++_developRequest;
        _pollutionStackPreview = null;
        _pollutionPreviewCancellation?.Cancel();
        _developPreviewSource = null;
        _developPreviewKey = null;
        ClearVideoPreview();
        Timelapse = document.Timelapse;
        Advanced = document.Advanced;
        _finalDevelopment = document.GetDevelopment();
        DevelopTarget = DevelopTarget.Full;
        SelectedPhotos.Clear();
        NotifyDevelopSelection();
        OnPropertyChanged(nameof(Develop));
        Sky = document.Sky;
        foreach (var p in new[]
        {
            nameof(Timelapse),
            nameof(Advanced),
            nameof(Sky)
        }

        )
        {
            OnPropertyChanged(p);
        }

        StudioChanged();
    }

    private void ResetStudio() => LoadStudio(new());
    public void ClearVideoPreview()
    {
        VideoPreview = null;
        VideoCount = 0;
        _videoTimeline = null;
        _previewSignature = null;
        OnPropertyChanged(nameof(CanPlayVideo));
        _playbackFrames.Clear();
        if (_previewDirectory is { } path)
        {
            _previewDirectory = null;
            string root = Path.GetFullPath(Path.GetTempPath());
            if (Path.GetFullPath(path).StartsWith(root, StringComparison.OrdinalIgnoreCase) && Path.GetFileName(path).StartsWith("StarTrailStudio-preview-", StringComparison.Ordinal))
            {
                try
                {
                    Directory.Delete(path, true);
                }
                catch (IOException ex)
                {
                    System.Diagnostics.Trace.WriteLine($"Preview cleanup deferred: {ex.Message}");
                }
            }
        }
    }

    private void LoadVideoFrame()
    {
        if (_previewDirectory is null || VideoCount == 0)
        {
            return;
        }

        if (_playbackFrames.TryGetValue(VideoPosition, out var cached))
        {
            VideoPreview = cached;
            return;
        }

        string path = Path.Combine(_previewDirectory, $"{VideoPosition:D6}.jpg");
        if (!File.Exists(path))
        {
            return;
        }

        try
        {
            VideoPreview = _codec.ToBitmapSource(_codec.DecodePreview(path, 960));
            if (_playbackFrames.Count >= 16)
            {
                _playbackFrames.Remove(_playbackFrames.Keys.First());
            }

            _playbackFrames[VideoPosition] = VideoPreview;
        }
        catch (IOException ex)
        {
            InvalidateVideoPreview();
            StatusText = ex.Message;
        }
    }

    public void EditStudioRegion(string kind)
    {
        if (kind == "sky") { EditStackingMaskCommand.Execute(null); return; }
        if (IsBusy || GetIncludedPaths().Length == 0)
        {
            return;
        }

        try
        {
            string path = SelectedFrame is { IsFinalImage: false } frame ? frame.FilePath : GetIncludedPaths()[0];
            var image = _codec.ToBitmapSource(_codec.DecodePreview(path, 1400));
            ImageRegion? region = kind switch
            {
                "crop" => Timelapse.Crop,
                "reference" => Timelapse.Reference,
                _ => null
            };
            var editor = new MaskEditorWindow(image, Sky, region)
            {
                Owner = Application.Current.MainWindow
            };
            if (editor.ShowDialog() != true)
            {
                return;
            }

            ApplyStudioRegion(kind, editor);
        }
        catch (Exception ex)
        {
            _dialogs.ShowError(ex.Message);
        }
    }

    public void ShowReconstruction(bool before, bool overlay)
    {
        var source = ReconstructionSource(before);
        if (source is null)
        {
            return;
        }

        var pixels = RegionalDevelop.Apply(source, FinalDevelopment, FinalMask, CancellationToken.None, FinalRegion).ToPixels();
        var reconstructed = SelectedStackVersion is { } version ? version.Reconstruction : _reconstructed;
        if (overlay && reconstructed?.Length == source.Width * source.Height)
        {
            for (int i = 0; i < reconstructed.Length; i++)
            {
                if (reconstructed[i] > 0)
                {
                    pixels.Pixels[i * 4] = 30;
                    pixels.Pixels[i * 4 + 1] = 180;
                    pixels.Pixels[i * 4 + 2] = 255;
                }
            }
        }

        ++_previewRequest;
        _showingStackPreview = true;
        PreviewImage = _codec.ToBitmapSource(pixels);
        PreviewPixelWidth = source.Width;
    }

    private async Task<PixelBuffer> RenderAdvancedStillAsync(string[] paths, ImageFrame[]? corrections, IProgress<StackProgress> progress, CancellationToken token, CumulativeOutput? output)
    {
        token.ThrowIfCancellationRequested();
        await EnsureRegionalMaskAsync(paths, token);
        var document = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(CreateDocument()))!;
        ValidateRegionalStacking(document);
        string inputSignature = InputSignature();
        string signature = inputSignature + JsonSerializer.Serialize(new { document.Advanced, document.Sky, document.Stacking });
        var processingMask = StillProcessingMask(document);
        string changedSourcesMessage = GetResourceText("StackSourcesChanged", "The source images changed during stacking. Stack again.");
        if (output is null && _linearSignature == signature && _linearFinal is not null)
        {
            return await Task.Run(() => RegionalDevelop.Apply(_linearFinal, document.GetDevelopment(), document.Sky, token, _finalDevelopRegion).ToPixels(), token);
        }

        var rendered = await Task.Run(() =>
        {
            if (document.Stacking.FillGaps && document.Advanced.Gaps == GapMethod.Off)
            {
                document.Advanced.Gaps = GapMethod.Conservative;
            }

            var settings = new TimelapseSettings
            {
                Mode = TimelapseMode.Accumulative,
                Height = 0,
                Reverse = document.Stacking.ReverseOrder,
                Comet = document.Stacking.CometEnabled && document.Stacking.SkyMethod == GroundStackingMethod.Lighten
            };
            int[] indices;
            SelectStillFrames(paths, settings, out indices);
            var phases = ActiveStackPhasePlan(document, indices.Length, output);
            var reporter = new StillStackProgressReporter(paths, progress, token, document.Stacking.AlignFrames, document.Stacking.ReferenceFramePath, phases);
            reporter.Work(StillStackWork.Preparing);
            var (pipeline, preparedPaths) = CreateRegionalPipeline(paths, corrections, document, reporter, token);
            var developments = document.Frames.ToDictionary(f => f.FilePath, f => f, StringComparer.OrdinalIgnoreCase);
            pipeline.DevelopFrame = (i, image) => DevelopPipelineFrame(image, developments[preparedPaths[i]], document.Sky, pipeline, i, token);
            var renderer = new SequenceRenderer(pipeline, document.Advanced, processingMask, token, preparedPaths.Select(p => developments[p].LightPollution).ToArray(), document.Stacking.GroundMethod, document.Stacking) { StackStageProgress = reporter.Stage, SkyNoiseProgress = reporter.SkyNoise, ReconstructionStarting = () => reporter.Work(StillStackWork.Reconstructing) };
            // Cumulative outputs have different input windows and keep their existing bounded flow.
            renderer.StackReuse = StillReuseFor(output, document, preparedPaths, token);
            var result = RenderStillOutputs(reporter, token, output, document, renderer, settings, indices);
            token.ThrowIfCancellationRequested();
            if (inputSignature != InputSignature()) { throw new IOException(changedSourcesMessage); }
            _finalDevelopRegion = document.Stacking.CropToCommonArea ? pipeline.Common : null;
            _linearFinal = renderer.Output(result, settings, document.Stacking.CropToCommonArea, false);
            CropReconstructionOverlay(pipeline);
            if (_linearBefore is not null)
            {
                _linearBefore = renderer.Output(_linearBefore, settings, document.Stacking.CropToCommonArea, false);
            }

            _linearSignature = signature;
            reporter.Work(StillStackWork.Developing);
            var developed = RegionalDevelop.Apply(_linearFinal, document.GetDevelopment(), document.Sky, token, _finalDevelopRegion).ToPixels();
            StoreSkyNoiseReport(_stillStackCache.PreserveNoiseReport(renderer.GetSkyNoiseReport(), renderer.StackReuse is not null), preparedPaths, indices);
            return developed;
        }, token);
        NotifySkyNoiseReport();
        return rendered;
    }

    private SkyMask StillProcessingMask(ProjectDocument document)
    {
        if (document.Sky.IsDefined || NeedsAdvancedProcessing || !(document.Stacking.CometEnabled || document.Stacking.FillGaps)) { return document.Sky; }
        // Classic comet and gap filling affect the full frame when no sky mask was chosen.
        // Keep that behavior while computing their pixel values in linear floating point.
        return new SkyMask { Polygon = [new(0, 0), new(1, 0), new(1, 1), new(0, 1)], Feather = 0 };
    }

    private static LinearImage DevelopPipelineFrame(LinearImage image, ImageFrame frame, SkyMask commonMask, FramePipeline pipeline, int index, CancellationToken token)
    {
        return FrameDevelopment.Apply(image, frame, commonMask, pipeline, index, token);
    }
    public async Task GenerateVideoAsync(string kind)
    {
        if (!CanGenerateVideo)
        {
            return;
        }

        string[] paths = GetIncludedPaths();
        if (paths.Length == 0)
        {
            return;
        }

        string? destination = SelectVideoDestination(kind);
        if (destination is null)
        {
            return;
        }

        _operationCancellation = new();
        IsBusy = true;
        var token = _operationCancellation.Token;
        bool reportVideoProgress = true;
        try
        {
            BeginVideoProgress(paths);
            var corrections = await PrepareCorrectionsAsync(paths, token);
            var document = JsonSerializer.Deserialize<ProjectDocument>(JsonSerializer.Serialize(CreateDocument()))!;
            var settings = document.Timelapse;
            int[] indices;
            SelectVideoFrames(kind, paths, settings, out indices);
            PrepareVideoDirectory(kind, ref destination);
            var progress = new Progress<TimelapseProgress>(p =>
            {
                if (reportVideoProgress) { ReportVideoProgress(p, kind, token); }
            });
            string output = destination!;
            var curves = await Task.Run(() => new TimelapseExportService(_codec, new(paths, corrections, document, indices, kind, output), progress, token).Run(), token);
            reportVideoProgress = false;
            _originalCurve = curves.Original;
            _correctedCurve = curves.Corrected;
            PublishVideoResult(kind, indices, output);
            ProgressValue = 100;
        }
        catch (OperationCanceledException)
        {
            if (kind == "preview")
            {
                ClearVideoPreview();
            }

            StatusText = StudioLanguage == "es" ? "Operación cancelada" : "Operation cancelled";
        }
        catch (Exception ex)
        {
            if (kind == "preview")
            {
                ClearVideoPreview();
            }

            _dialogs.ShowError(ex.Message + (kind == "mp4" ? "\nPuedes exportar una secuencia de imágenes / You can export an image sequence." : ""));
        }
        finally
        {
            reportVideoProgress = false;
            _videoPhaseTotal = 0;
            _videoDetectTrails = false;
            _operationCancellation.Dispose();
            _operationCancellation = null;
            IsBusy = false;
        }
    }

    private void CropReconstructionOverlay(FramePipeline pipeline)
    {
        if (_reconstructed is not null && _linearFinal is not null && (_linearFinal.Width != pipeline.Width || _linearFinal.Height != pipeline.Height))
        {
            var cropped = new float[_linearFinal.Width * _linearFinal.Height];
            var common = pipeline.Common;
            for (int y = 0; y < _linearFinal.Height; y++)
            {
                for (int x = 0; x < _linearFinal.Width; x++)
                {
                    int sx = Math.Clamp((int)((common.X + (x + .5) / _linearFinal.Width * common.Width) * pipeline.Width), 0, pipeline.Width - 1), sy = Math.Clamp((int)((common.Y + (y + .5) / _linearFinal.Height * common.Height) * pipeline.Height), 0, pipeline.Height - 1);
                    cropped[y * _linearFinal.Width + x] = _reconstructed[sy * pipeline.Width + sx];
                }
            }

            _reconstructed = cropped;
        }
    }

    private LinearImage RenderStillOutputs(StillStackProgressReporter progress, CancellationToken token, CumulativeOutput? output, ProjectDocument document, SequenceRenderer renderer, TimelapseSettings settings, int[] indices)
    {
        LinearImage? result = null;
        int[] outputs = Enumerable.Range(0, indices.Length).Where(i => i == indices.Length - 1 || output?.ShouldSave(i + 1, indices.Length) == true).ToArray();
        for (int number = 0; number < outputs.Length; number++)
        {
            token.ThrowIfCancellationRequested();
            int i = outputs[number];
            progress.BeginOutput(indices.Take(i + 1).ToArray(), number + 1, outputs.Length);
            result = renderer.Render(indices, i, settings, true, document.Stacking.CometBothEnds, document.Stacking.CometLength,
                progress.Preview);
            _linearBefore = renderer.BeforeReconstruction;
            _reconstructed = renderer.Reconstructed;
            if (output is not null)
            {
                progress.Work(StillStackWork.Saving);
                output.Save(renderer.Output(RegionalDevelop.Apply(result, document.GetDevelopment(), document.Sky, token), settings, document.Stacking.CropToCommonArea, false).ToPixels(), i + 1, token);
            }

            progress.CompleteOutput(result);
        }

        return result ?? throw new InvalidOperationException("No output frames.");
    }

    private void SelectVideoFrames(string kind, string[] paths, TimelapseSettings settings, out int[] indices)
    {
        if (kind == "mp4" && settings.Height == 0)
        {
            throw new InvalidOperationException(StudioLanguage == "es" ? "Selecciona 1080p o 4K para MP4." : "Select 1080p or 4K for MP4.");
        }

        indices = settings.Select(paths.Length);
        if (RemoveNonStellarTrails && UseEndpointsAsReferences && CanUseEndpointsAsReferences)
        {
            indices = indices.Where(i => i > 0 && i + 1 < paths.Length).ToArray();
        }

        if (indices.Length == 0)
        {
            throw new InvalidOperationException(StudioLanguage == "es" ? "El intervalo está vacío." : "The range is empty.");
        }
    }

    private string? SelectVideoDestination(string kind)
    {
        string? destination = null;
        if (kind == "mp4")
        {
            var dialog = new Microsoft.Win32.SaveFileDialog
            {
                Filter = "MP4|*.mp4",
                FileName = ProjectName + ".mp4"
            };
            if (dialog.ShowDialog() != true)
            {
                return null;
            }

            destination = dialog.FileName;
            if (Frames.Any(f => string.Equals(Path.GetFullPath(f.FilePath), Path.GetFullPath(destination), StringComparison.OrdinalIgnoreCase)))
            {
                _dialogs.ShowError(StudioLanguage == "es" ? "Elige un archivo de salida distinto de los originales." : "Choose an output file different from the originals.");
                return null;
            }
        }
        else if (kind != "preview")
        {
            destination = _dialogs.SelectFolder();
            if (destination is null)
            {
                return null;
            }
        }

        return destination ?? string.Empty;
    }

    private int _videoPhaseTotal;
    private bool _videoDetectTrails;

    private void BeginVideoProgress(string[] paths)
    {
        _videoDetectTrails = NeedsTrailAnalysis(paths, GetCorrections(paths));
        _videoPhaseTotal = (Timelapse.Deflicker ? 4 : 3) + (_videoDetectTrails ? 1 : 0);
        ProgressValue = 0;
    }

    private void ReportVideoProgress(TimelapseProgress progress, string kind, CancellationToken token)
    {
        if (token.IsCancellationRequested) { return; }
        int phase = progress.Phase + (_videoDetectTrails ? 1 : 0);
        int phases = progress.Phases + (_videoDetectTrails ? 1 : 0);
        double fraction = progress.Done / (double)progress.Total;
        ProgressValue = Math.Min(99, (phase - 1 + fraction) * 100 / phases);
        string text = GetResourceText(VideoWorkTextKey(progress.Work, kind), "Timelapse");
        if (progress.Work is TimelapseWork.Analyzing or TimelapseWork.Rendering)
        {
            string counterKey = progress.Work == TimelapseWork.Analyzing ? "TimelapseInputProgressFormat" : "TimelapseOutputProgressFormat";
            text += " · " + string.Format(GetResourceText(counterKey, "Frames {0}/{1}"), progress.Done, progress.Total);
        }
        StatusText = PhaseStatusText(text + VideoSourceText(progress.CurrentPath), phase, phases);
    }

    private static string VideoWorkTextKey(TimelapseWork work, string kind) => work switch
    {
        TimelapseWork.Preparing => "TimelapsePreparing",
        TimelapseWork.Analyzing => "TimelapseAnalyzing",
        TimelapseWork.Rendering => kind switch
        {
            "preview" => "TimelapseRenderingPreview",
            "mp4" => "TimelapseRenderingMp4",
            _ => "TimelapseRenderingSequence"
        },
        _ => kind == "preview" ? "TimelapseFinishingPreview" : "TimelapseFinishingExport"
    };

    private string VideoSourceText(string? path)
    {
        if (path is null) { return string.Empty; }
        var frame = Frames.FirstOrDefault(f => string.Equals(f.FilePath, path, StringComparison.OrdinalIgnoreCase));
        string text = string.Empty;
        if (frame is not null)
        {
            text = " · " + string.Format(GetResourceText("StackFramePositionFormat", "Frame {0}/{1}"), frame.FrameNumber, Frames.Count);
        }
        return text + " · " + Path.GetFileName(path);
    }

    private void PublishVideoResult(string kind, int[] indices, string output)
    {
        if (kind == "preview")
        {
            _videoTimeline = new TimelapseTimeline(Timelapse, indices.Length);
            VideoCount = _videoTimeline.FrameCount;
            _videoPosition = 0;
            OnPropertyChanged(nameof(VideoPosition));
            LoadVideoFrame();
            _previewSignature = StudioSignature();
            OnPropertyChanged(nameof(CanPlayVideo));
        }

        OnPropertyChanged(nameof(OriginalCurve));
        OnPropertyChanged(nameof(CorrectedCurve));
        OnPropertyChanged(nameof(TimelapseSummary));
        if (kind == "preview")
        {
            StatusText = StudioLanguage == "es" ? "Previsualización lista. Pulsa Reproducir para verla." : "Preview ready. Press Play to watch it.";
        }
        else
        {
            StatusText = (StudioLanguage == "es" ? "Completado: " : "Completed: ") + output;
        }
    }

    private void PrepareVideoDirectory(string kind, ref string? destination)
    {
        if (kind == "preview")
        {
            ClearVideoPreview();
            _previewDirectory = Path.Combine(Path.GetTempPath(), "StarTrailStudio-preview-" + Guid.NewGuid().ToString("N"));
            destination = _previewDirectory;
        }
        else if (kind != "mp4")
        {
            destination = Path.Combine(destination!, "Timelapse-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + "-" + Guid.NewGuid().ToString("N")[..6]);
        }
    }

    private void ApplyStudioRegion(string kind, MaskEditorWindow editor)
    {
        if (kind == "crop")
        {
            Timelapse.Crop = editor.Region;
        }
        else
        {
            Timelapse.Reference = editor.Region;
        }

        StudioChanged("Timelapse." + kind);
    }

    private void SelectStillFrames(string[] paths, TimelapseSettings settings, out int[] indices)
    {
        indices = settings.Select(paths.Length);
        if (UseEndpointsAsReferences && CanUseEndpointsAsReferences)
        {
            indices = indices.Where(i => i > 0 && i + 1 < paths.Length).ToArray();
        }

        if (indices.Length == 0)
        {
            throw new InvalidOperationException("No output frames.");
        }
    }
}








