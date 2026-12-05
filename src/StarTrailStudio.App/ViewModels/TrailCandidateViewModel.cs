using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.ViewModels;

public sealed class TrailCandidateViewModel(TrailCandidate model, int index, Action changed) : ObservableObject
{
    public void RefreshTypeFilter()
    {
        OnPropertyChanged(nameof(IsEnabled));
    }

    public string Icon => model.Kind switch
    {
        TrailKind.Star => "★", TrailKind.Aircraft => "✈",
        TrailKind.Satellite => "🛰\uFE0E",
        TrailKind.Asteroid => "☄",
        _ => "?"
    };
    public string Label => $"#{index}";
    public string Details => string.Format(System.Windows.Application.Current?.TryFindResource("TrailPositionHelp") as string ?? "Trail #{0}: start ({1:P0}, {2:P0}), end ({3:P0}, {4:P0}). X is measured from the left; Y from the top. Check to remove this trail.", index, model.X1, model.Y1, model.X2, model.Y2);
    public TrailKindOption[] KindOptions { get; } = Enum.GetValues<TrailKind>().Where(k => k != TrailKind.Star).Select(k => new TrailKindOption(k, System.Windows.Application.Current?.TryFindResource("Kind" + k) as string ?? k.ToString())).ToArray();

    public TrailKind Kind
    {
        get => model.Kind;
        set
        {
            if (model.Kind == value)
            {
                return;
            }

            model.Kind = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(Icon));
            OnPropertyChanged(nameof(Label));
            RefreshTypeFilter();
            changed();
        }
    }

    public bool IsEnabled
    {
        get => model.IsEnabled;
        set
        {
            if (model.IsEnabled == value)
            {
                return;
            }

            model.IsEnabled = value;
            OnPropertyChanged();
            changed();
        }
    }
}

public sealed record TrailKindOption(TrailKind Kind, string Name);
