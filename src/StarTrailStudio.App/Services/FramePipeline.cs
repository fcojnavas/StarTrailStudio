using StarTrailStudio.Core.Models;
using StarTrailStudio.Imaging;
using StarTrailStudio.Processing;

namespace StarTrailStudio.App.Services;
/// <summary>Shared, bounded-memory input preparation for stills and video. Coordinates remain in the reference frame.</summary>
public sealed class FramePipeline
{
    public sealed record PreparationState(int Width, int Height, FrameShift[] Shifts, ImageRegion Common, double[] Times, double[] Exposures);
    public PreparationState PreparedState => new(Width, Height, _shifts, Common, Times, Exposures);
    private readonly IImageCodec _codec;
    private readonly PreparedFrameCache? _preparedCache;
    private readonly string[] _paths;
    private readonly ImageFrame[]? _corrections;
    private readonly int? _maximum;
    private readonly CancellationToken _token;
    private readonly FrameShift[] _shifts;
    private readonly Dictionary<int, LinearImage> _cache = [];
    private readonly Queue<int> _order = [];
    private readonly int _capacity;
    private readonly int _sequenceCount;
    private readonly Action<int>? _progress;
    public Func<int, LinearImage, LinearImage>? DevelopFrame { get; set; }
    public int Count => _paths.Length;
    public int IndexOf(string path) => Array.FindIndex(_paths, p => string.Equals(p, path, StringComparison.OrdinalIgnoreCase));
    public int Width { get; }
    public int Height { get; }
    public ImageRegion Common { get; private set; } = new();
    public double[] Times { get; }
    public double[] Exposures { get; }

    public FramePipeline(IImageCodec codec, string[] paths, ImageFrame[]? corrections, FramePreparation preparation, CancellationToken token, Action<int>? progress = null, PreparedFrameCache? preparedCache = null)
    {
        bool align = preparation.Align;
        int? maximum = preparation.Maximum;
        double cadence = preparation.Cadence;
        ValidatePreparation(paths, cadence);

        _codec = codec;
        _preparedCache = preparedCache;
        _paths = paths;
        _sequenceCount = preparation.SequenceCount ?? paths.Length;
        _corrections = corrections;
        _maximum = maximum;
        _token = token;
        _progress = progress;
        token.ThrowIfCancellationRequested();
        if (preparation.Reuse is { } preparedState)
        {
            Width = preparedState.Width;
            Height = preparedState.Height;
            _shifts = preparedState.Shifts;
            Common = preparedState.Common;
            Times = preparedState.Times;
            Exposures = preparedState.Exposures;
            _capacity = Math.Max(0, Math.Min(4, (int)(128L * 1024 * 1024 / (Width * (long)Height * 12))));
            return;
        }
        _shifts = new FrameShift[paths.Length];
        Times = new double[paths.Length];
        Exposures = new double[paths.Length];
        var first = codec.DecodeLinear(paths[0], maximum);
        Width = first.Width;
        Height = first.Height;
        _capacity = Math.Max(0, Math.Min(4, (int)(128L * 1024 * 1024 / (Width * (long)Height * 12))));
        FrameAlignment? alignment = align ? new(first.ToPixels(), token) : null;
        var bounds = (Left: 0, Top: 0, Right: Width, Bottom: Height);
        var firstMetadata = codec.ReadMetadata(paths[0]);
        bool reliableTimes = ReadSequenceMetadata(cadence, alignment, ref bounds, firstMetadata);
        if (!reliableTimes)
        {
            for (int i = 0; i < Times.Length; i++)
            {
                Times[i] = i * cadence;
            }
        }

        if (bounds.Right <= bounds.Left || bounds.Bottom <= bounds.Top)
        {
            throw new InvalidOperationException("No common image area.");
        }

        Common = new()
        {
            X = bounds.Left / (double)Width,
            Y = bounds.Top / (double)Height,
            Width = (bounds.Right - bounds.Left) / (double)Width,
            Height = (bounds.Bottom - bounds.Top) / (double)Height
        };
    }

    private static void ValidatePreparation(string[] paths, double cadence)
    {
        if (paths.Length == 0) { throw new ArgumentException("No included images."); }
        if (!double.IsFinite(cadence) || cadence <= 0) { throw new ArgumentException("Cadence must be positive."); }
    }

    public LinearImage Read(int index)
    {
        _token.ThrowIfCancellationRequested();
        _progress?.Invoke(index);
        if (_cache.TryGetValue(index, out var cached))
        {
            return cached.Copy();
        }

        var image = _preparedCache?.Read(index, _token) ?? Prepare(index);
        _preparedCache?.Store(index, image, _token);
        if (_capacity == 0)
        {
            return image;
        }

        while (_cache.Count >= _capacity)
        {
            _cache.Remove(_order.Dequeue());
        }

        _cache[index] = image;
        _order.Enqueue(index);
        return image.Copy();
    }

    private LinearImage Prepare(int index)
    {
        var image = _codec.DecodeLinear(_paths[index], _maximum);
        CorrectFrame(index, image);
        var shift = new FrameShift(-_shifts[index].X, -_shifts[index].Y);
        if (shift.X != 0 || shift.Y != 0)
        {
            var translated = new LinearImage(Width, Height);
            for (int y = Math.Max(0, shift.Y); y < Math.Min(Height, Height + shift.Y); y++)
            {
                Array.Copy(image.Data, ((y - shift.Y) * Width + Math.Max(0, -shift.X)) * 3, translated.Data, (y * Width + Math.Max(0, shift.X)) * 3, (Width - Math.Abs(shift.X)) * 3);
            }

            image = translated;
        }

        if (DevelopFrame is not null) { image = DevelopFrame(index, image); }
        return image;
    }

    public SkyMask MaskInReference(int index, SkyMask mask)
    {
        var shift = _shifts[index];
        if (shift.X == 0 && shift.Y == 0) { return mask; }
        ImagePoint Map(ImagePoint p) => new(p.X - shift.X / (double)Width, p.Y - shift.Y / (double)Height);
        return new SkyMask
        {
            Polygon = mask.Polygon.Select(Map).ToList(),
            Strokes = mask.Strokes.Select(s => new MaskStroke(s.Points.Select(Map).ToList(), s.Radius, s.Erase)).ToList(),
            Inverted = mask.Inverted,
            Feather = mask.Feather
        };
    }
    public LinearImage ReadLightPollutionReference(int index = 0)
    {
        _token.ThrowIfCancellationRequested();
        // Use identical reference sampling for the comparison, video preview and native exports.
        var image = _codec.DecodeLinear(_paths[index], 1200);
        var shift = _shifts[index];
        if (shift.X != 0 || shift.Y != 0) { image = image.Resample(image.Width, image.Height, shift.X / (double)Width, shift.Y / (double)Height); }
        return DevelopFrame is null ? image : DevelopFrame(index, image);
    }

    private void ApplyLinearCorrections(LinearImage image, LinearImage before, LinearImage after, PixelBuffer original, PixelBuffer corrected)
    {
        // Reuse reviewed mask decisions, preserving full precision outside corrected excess light.
        for (int p = 0; p < Width * Height; p++)
        {
            for (int c = 0; c < 3; c++)
            {
                if (corrected.Pixels[p * 4 + 2 - c] < original.Pixels[p * 4 + 2 - c])
                {
                    image.Data[p * 3 + c] = Math.Min(image.Data[p * 3 + c], Math.Max(before.Data[p * 3 + c], after.Data[p * 3 + c]));
                }
            }
        }
    }

    private void RegisterCameraShift(FrameAlignment? alignment, ref (int Left, int Top, int Right, int Bottom) bounds, int i)
    {
        if (alignment is not null && i > 0)
        {
            var frame = _codec.DecodeLinear(_paths[i], _maximum).ToPixels();
            if (!alignment.TryEstimate(frame, out _shifts[i], _token))
            {
                throw new InvalidOperationException("Camera alignment is uncertain. Disable alignment or use a textured foreground.");
            }

            bounds.Left = Math.Max(bounds.Left, -_shifts[i].X);
            bounds.Top = Math.Max(bounds.Top, -_shifts[i].Y);
            bounds.Right = Math.Min(bounds.Right, Width - _shifts[i].X);
            bounds.Bottom = Math.Min(bounds.Bottom, Height - _shifts[i].Y);
        }
    }

    private bool ReadSequenceMetadata(double cadence, FrameAlignment? alignment, ref (int Left, int Top, int Right, int Bottom) bounds, ImageMetadata firstMetadata)
    {
        DateTime? origin = null;
        bool reliableTimes = true;
        for (int i = 0; i < _paths.Length; i++)
        {
            _token.ThrowIfCancellationRequested();
            _progress?.Invoke(i);
            var metadata = _codec.ReadMetadata(_paths[i]);
            ValidateDimensions(firstMetadata, metadata);
            var exif = PhotoExif.Read(_paths[i]);
            Exposures[i] = exif.ExposureSeconds;
            origin ??= exif.CapturedAt;
            Times[i] = exif.CapturedAt is { } date && origin is { } start ? (date - start).TotalSeconds : i * cadence;
            if (i < _sequenceCount && (exif.CapturedAt is null || (i > 0 && Times[i] <= Times[i - 1])))
            {
                reliableTimes = false;
            }

            RegisterCameraShift(alignment, ref bounds, i);
        }

        return reliableTimes;
    }

    private void CorrectFrame(int index, LinearImage image)
    {
        if (_corrections is null || index >= _corrections.Length || !_corrections[index].Trails.Any(t => t.IsEnabled)) { return; }
        if (index > 0 && index + 1 < _sequenceCount)
        {
            var before = _codec.DecodeLinear(_paths[index - 1], _maximum);
            var after = _codec.DecodeLinear(_paths[index + 1], _maximum);
            var beforePixels = before.ToPixels();
            var afterPixels = after.ToPixels();
            var original = image.ToPixels();
            var corrected = TemporalTrailCleaner.Correct(beforePixels, original, afterPixels, _corrections[index].Trails.Where(t => t.Kind != TrailKind.Star), _token);
            ApplyLinearCorrections(image, before, after, original, corrected);
            TemporalTrailCleaner.RemoveStars(image, beforePixels, original, afterPixels, _corrections[index].Trails, _token);
        }
        else { CorrectEndpointStars(index, image); }
    }

    private void CorrectEndpointStars(int index, LinearImage image)
    {
        if (!_corrections![index].Trails.Any(t => t.Kind == TrailKind.Star && t.IsEnabled)) { return; }
        var original = image.ToPixels();
        int adjacentIndex = index == 0 ? 1 : index - 1;
        var adjacent = _sequenceCount > 1 ? _codec.DecodeLinear(_paths[adjacentIndex], _maximum).ToPixels() : original;
        TemporalTrailCleaner.RemoveStars(image, adjacent, original, adjacent, _corrections[index].Trails, _token);
    }

    private static void ValidateDimensions(ImageMetadata firstMetadata, ImageMetadata metadata)
    {
        if (metadata.Width != firstMetadata.Width || metadata.Height != firstMetadata.Height)
        {
            throw new ArgumentException("Included image dimensions differ.");
        }
    }
}

