using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;

public sealed class SequenceRenderer
{
    private readonly FramePipeline _frames;
    private readonly AdvancedSettings _advanced;
    private readonly GroundStackingMethod? _groundMethod;
    private readonly StackingSettings? _regional;
    private readonly float[]? _mask;
    private readonly CancellationToken _token;
    private readonly LightPollutionCorrection? _lightPollution;
    private readonly IReadOnlyList<LightPollutionSettings?>? _photoPollution;
    private int _photoCorrectionIndex = -1;
    private LightPollutionCorrection? _photoCorrection;
    private LinearImage? _cumulative;
    private int _lastOutput = -1;
    private int _cumulativeFirst = -1;
    private bool[] _measured = [];
    public Action<LinearStackingStage>? StackStageProgress { get; set; }
    public Func<int[], LinearStackingReuse>? StackReuse { get; set; }
    public Action<int, bool>? SkyNoiseProgress { get; set; }
    public Action? ReconstructionStarting { get; set; }
    public double[] Levels { get; private set; } = [];
    public double[] Corrections { get; private set; } = [];
    public float[]? Reconstructed { get; private set; }
    public LinearImage? BeforeReconstruction { get; private set; }
    private SkyNoiseReducer? _skyNoiseReducer;
    public SkyNoiseReductionReport? GetSkyNoiseReport() => _skyNoiseReducer?.CreateReport();

    public SequenceRenderer(FramePipeline frames, AdvancedSettings settings, SkyMask mask, CancellationToken token, IReadOnlyList<LightPollutionSettings?>? photoPollution = null, GroundStackingMethod? groundMethod = null, StackingSettings? regional = null)
    {
        _frames = frames;
        _groundMethod = groundMethod;
        _regional = regional;
        _photoPollution = photoPollution;
        _advanced = settings;
        _token = token;
        (_lightPollution, mask) = PrepareLightPollution(frames, InheritedPollution(settings, photoPollution), mask, token);
        mask = PhotoSkyMask(frames, photoPollution, mask, token);
        _mask = mask.IsDefined ? SkyMaskRasterizer.Rasterize(mask, frames.Width, frames.Height, token) : null;
        if (RequiresRegionalMask(settings, groundMethod, regional) && _mask is null)
        {
            throw new InvalidOperationException("Define the sky mask first / Define primero la máscara de cielo.");
        }

        if (!double.IsFinite(settings.MaximumGapSeconds) || settings.MaximumGapSeconds <= 0)
        {
            throw new ArgumentException("Invalid maximum gap.");
        }
    }

    private static bool RequiresLegacyMask(AdvancedSettings settings, GroundStackingMethod? ground) => settings.Improved || settings.Gaps != GapMethod.Off || ground is GroundStackingMethod.RejectionMean or GroundStackingMethod.Darken;

    private static bool RequiresRegionalMask(AdvancedSettings settings, GroundStackingMethod? ground, StackingSettings? regional)
    {
        if (regional is null) { return RequiresLegacyMask(settings, ground); }
        bool lighten = regional.SkyMethod == GroundStackingMethod.Lighten;
        var actualGround = ground ?? regional.GroundMethod ?? (settings.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);
        return regional.SkyMethod != actualGround || lighten && (settings.Improved || settings.Gaps != GapMethod.Off);
    }

    private static LightPollutionSettings InheritedPollution(AdvancedSettings settings, IReadOnlyList<LightPollutionSettings?>? photos) => photos is null || photos.Any(p => p is null) ? settings.LightPollution : new();

    private static SkyMask PhotoSkyMask(FramePipeline frames, IReadOnlyList<LightPollutionSettings?>? photos, SkyMask mask, CancellationToken token)
    {
        if (mask.IsDefined || photos is null) { return mask; }
        for (int i = 0; i < photos.Count; i++)
        {
            if (photos[i] is not { Enabled: true } photo) { continue; }
            if (photo.Mask.IsDefined) { return frames.MaskInReference(i, photo.Mask); }
            var proposed = AutomaticSkyMask.Detect(frames.ReadLightPollutionReference(i), token);
            proposed.Feather = photo.Mask.Feather;
            return proposed;
        }
        return mask;
    }

    private static (LightPollutionCorrection? Correction, SkyMask Mask) PrepareLightPollution(FramePipeline frames, LightPollutionSettings settings, SkyMask mask, CancellationToken token, int index = 0)
    {
        if (!settings.Enabled)
        {
            return (null, mask);
        }
        var reference = frames.ReadLightPollutionReference(index);
        var proposedMask = settings.Mask.IsDefined ? frames.MaskInReference(index, settings.Mask) : AutomaticSkyMask.Detect(reference, token);
        if (!settings.Mask.IsDefined)
        {
            proposedMask.Feather = settings.Mask.Feather;
        }
        var correction = new LightPollutionCorrection(reference, new() { Strength = settings.Strength, SkyExposure = settings.SkyExposure, Mask = proposedMask }, token);
        return (correction, mask.IsDefined ? mask : proposedMask);
    }

    public void Analyze(int[] indices, TimelapseSettings settings, Action<int>? progress = null)
    {
        _token.ThrowIfCancellationRequested();
        Levels = new double[indices.Length];
        _measured = new bool[indices.Length];
        Corrections = new double[indices.Length];
        if (!settings.Deflicker)
        {
            return; // Measure each input during rendering, avoiding a second decode pass.
        }
        for (int i = 0; i < indices.Length; i++)
        {
            _token.ThrowIfCancellationRequested();
            MeasureFrame(i, _frames.Read(indices[i]), settings.Reference);
            progress?.Invoke(i + 1);
        }

        Corrections = TemporalPhotometry.Corrections(Levels, settings.SmoothingRadius);
    }

    private void MeasureFrame(int position, LinearImage image, ImageRegion region)
    {
        if (position < _measured.Length && !_measured[position])
        {
            Levels[position] = TemporalPhotometry.Measure(image, region);
            _measured[position] = true;
        }
    }

    public LinearImage Render(int[] indices, int output, TimelapseSettings settings, bool still = false, bool bothEnds = false, double cometLength = 70, Action<int, LinearImage>? progress = null)
        => RenderRange(indices, new(0, output, settings.Mode), settings, (still, bothEnds, cometLength, progress));

    public LinearImage RenderMoment(int[] indices, TimelapseMoment moment, TimelapseSettings settings)
        => RenderRange(indices, moment, settings, (false, false, 70, null));

    private LinearImage RenderRange(int[] indices, TimelapseMoment moment, TimelapseSettings settings, (bool Still, bool BothEnds, double Length, Action<int, LinearImage>? Progress) options)
    {
        _token.ThrowIfCancellationRequested();
        int first = moment.Mode switch
        {
            TimelapseMode.Normal => moment.Last,
            TimelapseMode.Moving => Math.Max(moment.First, moment.Last - settings.Window + 1),
            _ => moment.First
        };
        int count = moment.Last - first + 1;
        var read = CreateFrameReader(indices, first, count, settings, options.Still);
        bool comet = settings.Comet && moment.Mode != TimelapseMode.Normal && UsesSkyTrails(options.Still);
        double Weight(int local)
        {
            if (!comet) { return 1; }
            return options.Still ? CometFade.Weight(local, count, options.Length, options.BothEnds) : TemporalCometWeight(settings, local, count);
        }
        ValidateCometMask(settings, options.Still, moment.Mode);
        var stacking = AnimationStackingOptions(options.Still, settings, comet);
        stacking = ApplyStackReuse(stacking, indices, (first, count), options.Still);
        var result = Combine(read, (first, count, moment.Last), (options.Still, moment.Mode, comet), stacking, comet ? Weight : null, options.Progress);
        if (!UsesSkyTrails(options.Still))
        {
            BeforeReconstruction = null;
            Reconstructed = null;
            return result;
        }
        return Reconstruct(result, indices, (first, count), moment.Mode, options.Still, read, Weight);
    }

    private LinearStackingOptions ApplyStackReuse(LinearStackingOptions options, int[] indices, (int First, int Count) range, bool still)
        => still && StackReuse is not null ? options with { Reuse = StackReuse(indices.Skip(range.First).Take(range.Count).ToArray()) } : options;

    private LinearStackingOptions AnimationStackingOptions(bool still, TimelapseSettings settings, bool comet)
    {
        if (still || !comet) { return StillStackingOptions(still, settings); }
        // Fade stellar residuals while preserving the estimated sky background
        // and the foreground method independently of the tail weights.
        return new(true, _advanced.Improved ? null : GroundStackingMethod.Lighten);
    }

    private LinearImage Combine(Func<int, LinearImage> read, (int First, int Count, int Last) range, (bool Still, TimelapseMode Mode, bool Comet) options, LinearStackingOptions stacking, Func<int, double>? weight, Action<int, LinearImage>? progress)
    {
        if (!options.Still && options.Mode == TimelapseMode.Accumulative && !_advanced.Improved && !options.Comet)
        {
            return AccumulateRange(read, range);
        }
        return options.Mode == TimelapseMode.Normal ? read(0) : LinearStacker.Stack(range.Count, read, _mask, stacking, weight, _token, progress);
    }

    private LinearImage AccumulateRange(Func<int, LinearImage> read, (int First, int Count, int Last) range)
    {
        if (_cumulativeFirst != range.First || range.Last < _lastOutput)
        {
            _cumulative = null;
            _lastOutput = range.First - 1;
            _cumulativeFirst = range.First;
        }
        for (int local = Math.Max(0, _lastOutput - range.First + 1); local < range.Count; local++)
        {
            _token.ThrowIfCancellationRequested();
            AppendCumulative(read(local), range.First + local);
        }
        return _cumulative!.Copy();
    }

    private bool UsesSkyTrails(bool still) => !still || _regional?.SkyMethod is null or GroundStackingMethod.Lighten;

    private void ValidateCometMask(TimelapseSettings settings, bool still, TimelapseMode animation)
    {
        if (settings.Comet && animation != TimelapseMode.Normal && _mask is null && UsesSkyTrails(still))
        {
            throw new InvalidOperationException("Define a sky mask to protect the foreground from comet fading.");
        }
    }

    private LinearStackingOptions StillStackingOptions(bool still, TimelapseSettings settings)
    {
        if (!still || _regional is null) { return new(_advanced.Improved, still ? _groundMethod : null, StageProgress: still ? StackStageProgress : null); }
        LinearImage? reference = null;
        if (_regional.UsesReference)
        {
            int index = _frames.IndexOf(_regional.ReferenceFramePath);
            if (index < 0) { throw new InvalidOperationException("Select an original reference photo / Selecciona una fotografía original de referencia."); }
            reference = ReadFrame(0, index, settings);
        }
        return new(_advanced.Improved, _groundMethod ?? _regional.GroundMethod, _regional.SkyMethod, reference, StackStageProgress);
    }

    private Func<int, LinearImage> CreateFrameReader(int[] indices, int first, int count, TimelapseSettings settings, bool still)
    {
        var noise = still && _advanced.SkyNoise.Enabled && _advanced.SkyNoise.Strength > 0 && UsesSkyTrails(still)
            ? new SkyNoiseReducer(count, i => _frames.Read(indices[first + i]), _mask, _advanced.SkyNoise, _token)
            : null;
        _skyNoiseReducer = noise;
        return local =>
        {
            int index = indices[first + local];
            if (noise is null) { return ReadFrame(first + local, index, settings); }
            SkyNoiseProgress?.Invoke(index, true);
            var image = ReadFrame(first + local, index, settings, noise.Reduce(local));
            SkyNoiseProgress?.Invoke(index, false);
            return image;
        };
    }

    private LinearImage ReadFrame(int position, int index, TimelapseSettings settings, LinearImage? prepared = null)
    {
        var image = prepared ?? _frames.Read(index);
        MeasureFrame(position, image, settings.Reference);
        if (_photoPollution?[index] is { } pollution)
        {
            if (pollution.Enabled)
            {
                if (_photoCorrectionIndex != index)
                {
                    _photoCorrection = PrepareLightPollution(_frames, pollution, new SkyMask(), _token, index).Correction;
                    _photoCorrectionIndex = index;
                }
                _photoCorrection?.Apply(image, _token);
            }
        }
        else { _lightPollution?.Apply(image, _token); }
        image.Expose(settings.Exposure + (position < Corrections.Length ? Corrections[position] : 0));
        return image;
    }

    private static double TemporalCometWeight(TimelapseSettings settings, int local, int count)
    {
        double length = settings.CometTail == CometTailMode.Fixed ? settings.CometTailFrames : Math.Max(1, count * settings.CometLength / 100);
        double position = Math.Clamp(1 - (count - 1d - local) / length, 0, 1);
        double minimum = settings.CometMinimum / 100;
        return minimum + (1 - minimum) * Math.Pow(position, settings.CometSoftness);
    }

    private void AppendCumulative(LinearImage next, int output)
    {
        if (_cumulative is null)
        {
            _cumulative = next;
        }
        else
        {
            for (int i = 0; i < next.Data.Length; i++)
            {
                _cumulative.Data[i] = Math.Max(_cumulative.Data[i], next.Data[i]);
            }
        }

        _lastOutput = output;
    }

    private LinearImage Reconstruct(LinearImage result, int[] indices, (int First, int Count) window, TimelapseMode mode, bool still, Func<int, LinearImage> read, Func<int, double> weight)
    {
        BeforeReconstruction = null;
        Reconstructed = null;
        if (_advanced.Gaps != GapMethod.Off && mode != TimelapseMode.Normal)
        {
            ReconstructionStarting?.Invoke();
            BeforeReconstruction = still ? result.Copy() : null;
            Reconstructed = new float[result.Width * result.Height];
            if (_advanced.Gaps == GapMethod.Advanced)
            {
                ReconstructObservedIntervals(result, indices, window.First, window.Count, read, weight);
            }
            else
            {
                result = TrailGapFiller.FillLinear(result, _mask!, Reconstructed, Math.Clamp((int)Math.Round(Math.Max(result.Width, result.Height) * 6d / 2200), 1, 24), _token);
            }
        }

        return result;
    }

    private void ReconstructObservedIntervals(LinearImage result, int[] indices, int first, int count, Func<int, LinearImage> read, Func<int, double> weight)
    {
        var anchors = new List<(int Position, List<StellarReconstruction.Star> Stars)>();
        for (int j = 0; j < count; j++)
        {
            _token.ThrowIfCancellationRequested();
            var stars = StellarReconstruction.Detect(read(j), _mask!, _token);
            foreach (var anchor in anchors.ToArray())
            {
                int a = indices[first + anchor.Position], b = indices[first + j];
                double dt = Math.Abs(_frames.Times[b] - _frames.Times[a]);
                if (dt > _advanced.MaximumGapSeconds)
                {
                    anchors.Remove(anchor);
                    continue;
                }

                ReconstructInterval(result, anchor.Stars, stars, a, b, dt, Math.Min(weight(anchor.Position), weight(j)));
            }

            if (stars.Count >= 6)
            {
                anchors.Add((j, stars));
            }

            if (anchors.Count > 8)
            {
                anchors.RemoveAt(1); // keep the oldest and recent reliable observations
            }
        }
    }

    private void ReconstructInterval(LinearImage result, List<StellarReconstruction.Star> from, List<StellarReconstruction.Star> to, int a, int b, double duration, double weight)
    {
        if (duration <= 0)
        {
            return;
        }

        double scale = Math.Max(result.Width, result.Height) / 1600d;
        var motion = StellarReconstruction.Match(from, to, 80 * scale, Math.Max(1.5, .35 * scale));
        if (motion is not null)
        {
            StellarReconstruction.Fill(result, _mask!, motion, Math.Min(.49, _frames.Exposures[a] / (2 * duration)), Math.Min(.49, _frames.Exposures[b] / (2 * duration)), Reconstructed!, weight);
        }
    }

    public LinearImage Output(LinearImage image, TimelapseSettings settings, bool commonCrop, bool even)
    {
        var crop = settings.Crop;
        var common = commonCrop ? _frames.Common : new ImageRegion();
        double x = common.X + crop.X * common.Width, y = common.Y + crop.Y * common.Height;
        double w = crop.Width * common.Width, h = crop.Height * common.Height;
        int height = settings.Height == 0 ? Math.Max(1, (int)Math.Round(image.Height * h)) : Math.Min(settings.Height, Math.Max(1, (int)Math.Round(image.Height * h)));
        int width = Math.Max(1, (int)Math.Round(height * image.Width * w / (image.Height * h)));
        if (even)
        {
            width = Math.Max(2, width / 2 * 2);
            height = Math.Max(2, height / 2 * 2);
        }

        return image.Resample(width, height, x, y, w, h);
    }
}

