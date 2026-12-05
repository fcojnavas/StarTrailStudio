using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.ViewModels;

public sealed class FrameItemViewModel(ImageFrame model, bool isFinalImage = false) : ObservableObject
{
    public ImageFrame Model { get; } = model;
    public string FilePath => Model.FilePath;
    public bool IsFinalImage { get; } = isFinalImage;
    private int _frameNumber;
    public int FrameNumber
    {
        get => _frameNumber;
        internal set => SetProperty(ref _frameNumber, value);
    }
    public StackVersion? StackVersion { get; init; }
    public string FileName => IsFinalImage ? $"{System.Windows.Application.Current?.TryFindResource("FinalImage") as string ?? "Imagen final"} {StackVersion?.Number}".TrimEnd() : Model.FileName;

    public void RefreshName() => OnPropertyChanged(nameof(FileName));
    public string Dimensions => Model.PixelWidth > 0 ? $"{Model.PixelWidth:N0} × {Model.PixelHeight:N0}" : "—";

    private IReadOnlyList<TrailCandidate>? _pendingTrails;
    public IReadOnlyList<TrailCandidate>? PendingTrails
    {
        get => _pendingTrails;
        set
        {
            _pendingTrails = value;
            RefreshAnalysis();
        }
    }

    private IReadOnlyList<TrailCandidate> DisplayTrails => PendingTrails ?? Model.Trails;
    public string TrailCountLabel => PendingTrails is not null || Model.TrailsAnalyzed ? $"↗ {DisplayTrails.Count}" : "";
    public string TrailTypeCounts => string.Join(" · ", Enum.GetValues<TrailKind>().Where(k => DisplayTrails.Any(t => t.Kind == k)).Select(k => $"{(k switch { TrailKind.Star => "★", TrailKind.Aircraft => "✈", TrailKind.Satellite => "🛰\uFE0E", TrailKind.Asteroid => "☄", _ => "?" })} {DisplayTrails.Count(t => t.Kind == k)}"));
    public IEnumerable<TrailTypeBadge> TrailTypeBadges => Enum.GetValues<TrailKind>().Where(k => DisplayTrails.Any(t => t.Kind == k)).Select(k => new TrailTypeBadge(k, DisplayTrails.Count(t => t.Kind == k)));
    public string TrailBreakdown => PendingTrails is not null || Model.TrailsAnalyzed ? string.Join(" · ", Enum.GetValues<TrailKind>().Where(k => DisplayTrails.Any(t => t.Kind == k)).Select(k => $"{System.Windows.Application.Current?.TryFindResource("Kind" + k) as string ?? k.ToString()}: {DisplayTrails.Count(t => t.Kind == k)}")) : "";

    public void RefreshAnalysis()
    {
        OnPropertyChanged(nameof(TrailCountLabel));
        OnPropertyChanged(nameof(TrailBreakdown));
        OnPropertyChanged(nameof(TrailTypeCounts));
        OnPropertyChanged(nameof(TrailTypeBadges));
    }

    public bool IsIncluded
    {
        get => !IsFinalImage && Model.IsIncluded;
        set
        {
            if (IsFinalImage || Model.IsIncluded == value)
            {
                return;
            }

            Model.IsIncluded = value;
            Model.State = value ? FrameState.Ready : FrameState.Excluded;
            OnPropertyChanged();
        }
    }
}

public sealed record TrailTypeBadge(TrailKind Kind, int Count)
{
    public string Label => $"{Kind switch { TrailKind.Star => "★", TrailKind.Aircraft => "✈", TrailKind.Satellite => "🛰\uFE0E", TrailKind.Asteroid => "☄", _ => "?" }} {Count}";
    public string Color => Kind switch
    {
        TrailKind.Star => "#80E6A0",
        TrailKind.Aircraft => "#FF9955",
        TrailKind.Satellite => "#40CFFF",
        TrailKind.Asteroid => "#DA85FF",
        _ => "#FFE066"
    };
}
