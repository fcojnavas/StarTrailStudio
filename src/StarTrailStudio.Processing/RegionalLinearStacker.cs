using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;

namespace StarTrailStudio.Processing;

internal sealed class RegionalLinearStacker(int count, Func<int, LinearImage> read, float[]? mask, LinearStackingOptions options, (Func<int, double>? Weight, CancellationToken Token, Action<int, LinearImage>? Progress) operation, (LinearImage? Sky, LinearImage? Ground)? cached)
{
    public static LinearImage Stack(int count, Func<int, LinearImage> read, float[]? mask, LinearStackingOptions options, Func<int, double>? weight, CancellationToken token, Action<int, LinearImage>? progress)
        => new RegionalLinearStacker(count, read, mask, options, (weight, token, progress), null).Run();

    public static LinearImage StackCached(int count, Func<int, LinearImage> read, float[]? mask, LinearStackingOptions options, (Func<int, double>? Weight, CancellationToken Token, Action<int, LinearImage>? Progress) operation, (LinearImage? Sky, LinearImage? Ground) cached)
        => new RegionalLinearStacker(count, read, mask, options, operation, cached).Run();

    private readonly GroundStackingMethod _groundMethod = GroundMode(options);
    private readonly bool _legacySky = cached.HasValue;
    public LinearImage Run()
    {
        Validate(count, mask, options.SkyMethod, _groundMethod);
        operation.Token.ThrowIfCancellationRequested();
        cached ??= (options.Reuse?.Read(LinearStackingZone.Sky), options.Reuse?.Read(LinearStackingZone.Ground));
        bool share = CanShareRegion(options, _groundMethod);
        int skyPasses = cached.Value.Sky is null ? LinearStackingStages.Passes(options.SkyMethod, options.Improved) : 0;
        int passes = RemainingPasses(share, skyPasses);
        var previews = CreatePreviews(count, mask, _groundMethod, options.Reference, operation.Progress, operation.Token);
        var skyOptions = ZoneOptions(options, share ? LinearStackingZone.Image : LinearStackingZone.Sky, 0, passes);
        var sky = Resolve(LinearStackingZone.Sky, () => RenderSky(skyOptions, previews));
        if (share) { return CompleteShared(sky); }
        previews?.SetSky(sky);
        var groundOptions = ZoneOptions(options with { Improved = false }, LinearStackingZone.Ground, skyPasses, passes);
        var ground = Resolve(LinearStackingZone.Ground, () => Region(count, read, _groundMethod, groundOptions, null, operation.Token, previews?.GroundProgress));
        Blend(sky, ground, mask, sky, operation.Token);
        operation.Progress?.Invoke(count, sky);
        return sky;
    }

    private int RemainingPasses(bool share, int skyPasses)
        => Math.Max(1, skyPasses + (share || cached.GetValueOrDefault().Ground is not null ? 0 : LinearStackingStages.Passes(_groundMethod, false)));

    private LinearImage Resolve(LinearStackingZone zone, Func<LinearImage> render)
    {
        var available = cached.GetValueOrDefault();
        var stored = zone == LinearStackingZone.Sky ? available.Sky : available.Ground;
        if (stored is not null) { return stored; }
        var image = render();
        operation.Token.ThrowIfCancellationRequested();
        options.Reuse?.Store(zone, image);
        return image;
    }

    private LinearImage RenderSky(LinearStackingOptions skyOptions, RegionPreviews? previews)
    {
        if (_legacySky && !options.Improved)
        {
            // Preserve legacy soft-mask weighting before region composition.
            return LinearStacker.Stack(count, read, mask, new LinearStackingOptions(false, StageProgress: skyOptions.StageProgress), operation.Weight, operation.Token, previews?.SkyProgress);
        }
        return Region(count, read, options.SkyMethod, skyOptions, operation.Weight, operation.Token, previews?.SkyProgress);
    }

    private LinearImage CompleteShared(LinearImage sky)
    {
        // Legacy weighted Lighten has an independently saved unweighted ground.
        if (!_legacySky) { options.Reuse?.Store(LinearStackingZone.Ground, sky); }
        operation.Progress?.Invoke(count, sky);
        return sky;
    }

    private static GroundStackingMethod GroundMode(LinearStackingOptions options) => options.GroundMethod ?? (options.Improved ? GroundStackingMethod.RejectionMean : GroundStackingMethod.Lighten);

    private static RegionPreviews? CreatePreviews(int count, float[]? mask, GroundStackingMethod ground, LinearImage? reference, Action<int, LinearImage>? progress, CancellationToken token)
    {
        if (progress is null) { return null; }
        return new RegionPreviews(count, mask, ground == GroundStackingMethod.SingleFrame ? reference : null, progress, token);
    }

    private static LinearStackingOptions ZoneOptions(LinearStackingOptions options, LinearStackingZone zone, int offset, int passes)
        => options with { StageProgress = options.StageProgress is null ? null : stage => options.StageProgress(stage with { Zone = zone, Pass = stage.Pass + offset, Passes = passes }) };

    private sealed class RegionPreviews(int count, float[]? mask, LinearImage? reference, Action<int, LinearImage> progress, CancellationToken token)
    {
        private readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
        private LinearImage? _buffer;
        private float[]? _previewMask;
        private LinearImage? CompletedSky { get; set; }
        public void SetSky(LinearImage sky) => CompletedSky = sky;
        public Action<int, LinearImage> SkyProgress => Sky;
        public Action<int, LinearImage> GroundProgress => Ground;
        public void Sky(int completed, LinearImage image) => Publish(completed, image, reference ?? image);
        public void Ground(int completed, LinearImage image) => Publish(completed, CompletedSky!, image);
        private void Publish(int completed, LinearImage sky, LinearImage ground)
        {
            if (completed != 1 && completed != count && _clock.ElapsedMilliseconds < 200) { return; }
            _clock.Restart();
            if (mask is null || ReferenceEquals(sky, ground)) { progress(completed, sky); return; }
            int width = Math.Min(1200, sky.Width), height = Math.Max(1, (int)(width * (double)sky.Height / sky.Width));
            var reducedSky = Reduce(sky, width, height);
            var reducedGround = Reduce(ground, width, height);
            _previewMask ??= ReduceMask(mask, sky.Width, sky.Height, width, height);
            _buffer ??= new LinearImage(width, height);
            Blend(reducedSky, reducedGround, _previewMask, _buffer, token);
            progress(completed, _buffer);
        }

        private static LinearImage Reduce(LinearImage image, int width, int height) => image.Width == width && image.Height == height ? image : image.Resample(width, height);
    
        private static float[] ReduceMask(float[] mask, int sourceWidth, int sourceHeight, int width, int height)
        {
            if (mask.Length != sourceWidth * sourceHeight) { throw new ArgumentException("Regional mask dimensions differ."); }
            if (width == sourceWidth && height == sourceHeight) { return mask; }
            var result = new float[width * height];
            for (int y = 0; y < height; y++)
            {
                int sourceRow = Math.Min(sourceHeight - 1, (int)((y + .5) * sourceHeight / height));
                for (int x = 0; x < width; x++) { result[y * width + x] = mask[sourceRow * sourceWidth + Math.Min(sourceWidth - 1, (int)((x + .5) * sourceWidth / width))]; }
            }
            return result;
        }
    }

    private static bool CanShareRegion(LinearStackingOptions options, GroundStackingMethod ground) => options.SkyMethod == ground && !(options.Improved && options.SkyMethod == GroundStackingMethod.Lighten);

    private static void Validate(int count, float[]? mask, GroundStackingMethod sky, GroundStackingMethod ground)
    {
        if (count < 1) { throw new ArgumentException("No frames."); }
        if (!Enum.IsDefined(sky) || !Enum.IsDefined(ground)) { throw new ArgumentException("Invalid regional stacking method."); }
        if (mask is null && sky != ground) { throw new InvalidOperationException("Define the sky mask first / Define primero la máscara de cielo."); }
    }

    private static void Blend(LinearImage sky, LinearImage ground, float[]? mask, LinearImage output, CancellationToken token)
    {
        if (mask is null || ground.Width != sky.Width || ground.Height != sky.Height || mask.Length != sky.Width * sky.Height) { throw new ArgumentException("Regional dimensions differ."); }
        ImageParallel.ForRows(sky.Width, sky.Height, (start, end) =>
        {
            for (int p = start * sky.Width; p < end * sky.Width; p++)
            {
                float m = mask[p];
                for (int c = 0; c < 3; c++) { int k = p * 3 + c; output.Data[k] = sky.Data[k] * m + ground.Data[k] * (1 - m); }
            }
        }, token);
    }

    private static LinearImage Region(int count, Func<int, LinearImage> read, GroundStackingMethod method, LinearStackingOptions options, Func<int, double>? weight, CancellationToken token, Action<int, LinearImage>? progress)
    {
        token.ThrowIfCancellationRequested();
        if (method == GroundStackingMethod.SingleFrame)
        {
            LinearStackingStages.Report(options.StageProgress, LinearStackingPhase.Reference, 1, 1);
            var single = (options.Reference ?? read(0)).Copy();
            progress?.Invoke(count, single);
            return single;
        }
        if (method == GroundStackingMethod.Darken)
        {
            LinearStackingStages.Report(options.StageProgress, LinearStackingPhase.Accumulating, 1, 1);
            return Darken(count, read, token, progress);
        }
        if (method == GroundStackingMethod.RejectionMean)
        {
            var first = read(0);
            // Reuse the established rejection threshold and RGB acceptance rule.
            return LinearStacker.Stack(count, read, new float[first.Width * first.Height], new LinearStackingOptions(false, GroundStackingMethod.RejectionMean, StageProgress: options.StageProgress), token: token, progress: progress);
        }
        if (!options.Improved) { return LinearStacker.Stack(count, read, null, new LinearStackingOptions(false, StageProgress: options.StageProgress), weight, token, progress); }
        var reference = read(0);
        var allSky = Enumerable.Repeat(1f, reference.Width * reference.Height).ToArray();
        return LinearStacker.Stack(count, read, allSky, new LinearStackingOptions(true, StageProgress: options.StageProgress), weight, token, progress);
    }

    private static LinearImage Darken(int count, Func<int, LinearImage> read, CancellationToken token, Action<int, LinearImage>? progress)
    {
        var result = read(0).Copy();
        progress?.Invoke(1, result);
        for (int f = 1; f < count; f++)
        {
            token.ThrowIfCancellationRequested();
            var image = read(f);
            if (image.Width != result.Width || image.Height != result.Height) { throw new ArgumentException("Frame dimensions differ."); }
            ImageParallel.ForRows(result.Width, result.Height, (start, end) =>
            {
                for (int p = start * result.Width; p < end * result.Width; p++)
                {
                    if (image.Luminance(p) >= result.Luminance(p)) { continue; }
                    for (int c = 0; c < 3; c++) { result.Data[p * 3 + c] = image.Data[p * 3 + c]; }
                }
            }, token);
            progress?.Invoke(f + 1, result);
        }
        return result;
    }
}

