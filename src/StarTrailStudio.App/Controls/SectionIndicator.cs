using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using StarTrailStudio.App.ViewModels;
using StarTrailStudio.Core.Models;

namespace StarTrailStudio.App.Controls;

public enum SectionState { Default, Active, Inactive }

public sealed class SectionIndicator : UserControl
{
    public static readonly DependencyProperty KeyProperty = DependencyProperty.Register(nameof(Key), typeof(string), typeof(SectionIndicator), new PropertyMetadata("", Changed));
    public string Key { get => (string)GetValue(KeyProperty); set => SetValue(KeyProperty, value); }
    private readonly Ellipse _dot = new() { Width = 8, Height = 8 };
    public SectionState State { get; private set; }

    public SectionIndicator()
    {
        Content = _dot;
        Margin = new Thickness(0, 0, 7, 0);
        VerticalAlignment = VerticalAlignment.Center;
        DataContextChanged += (_, e) =>
        {
            if (e.OldValue is MainWindowViewModel old) { PropertyChangedEventManager.RemoveHandler(old, ModelChanged, ""); }
            if (e.NewValue is MainWindowViewModel current) { PropertyChangedEventManager.AddHandler(current, ModelChanged, ""); }
            Refresh();
        };
    }

    private static void Changed(DependencyObject sender, DependencyPropertyChangedEventArgs e) => ((SectionIndicator)sender).Refresh();
    private void ModelChanged(object? sender, PropertyChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        if (!Dispatcher.CheckAccess())
        {
            Dispatcher.BeginInvoke(Refresh);
            return;
        }
        State = DataContext is MainWindowViewModel model ? Evaluate(model, Key) : SectionState.Default;
        Visibility = State == SectionState.Default ? Visibility.Collapsed : Visibility.Visible;
        _dot.SetResourceReference(Shape.FillProperty, State == SectionState.Active ? "IconAccentBrush" : "SecondaryTextBrush");
        bool es = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        string active = es ? "Configuración activa o ajustes modificados en uso." : "Enabled configuration or modified settings in use.";
        string inactive = es ? "Ajustes modificados; aplicación desactivada." : "Modified settings; application disabled.";
        string description = State == SectionState.Active ? active : inactive;
        ToolTip = State == SectionState.Default ? null : description;
        System.Windows.Automation.AutomationProperties.SetName(this, description);
    }

    public static SectionState Evaluate(MainWindowViewModel m, string key) => key.StartsWith("video-", StringComparison.Ordinal) ? Video(m, key) : Still(m, key);

    private static SectionState Still(MainWindowViewModel m, string key) => key switch
    {
        "develop" => Status(!m.ActiveDevelopment.IsNeutral, false),
        "stack" => Stack(m),
        "comet" => Comet(m),
        "cleaning" => Cleaning(m),
        "sky" => Sky(m),
        "sky-noise" => Noise(m.Advanced.SkyNoise),
        "light-pollution" => Pollution(m.ActiveLightPollution),
        "reconstruction" => Reconstruction(m),
        _ => SectionState.Default
    };

    private static SectionState Video(MainWindowViewModel m, string key) => key switch
    {
        "video-sequence" => Sequence(m.Timelapse),
        "video-output" => Output(m.Timelapse),
        "video-trails" => VideoTrails(m),
        "video-exposure" => VideoExposure(m.Timelapse),
        _ => SectionState.Default
    };

    private static SectionState Status(bool active, bool modified)
    {
        if (active) { return SectionState.Active; }
        return modified ? SectionState.Inactive : SectionState.Default;
    }
    private static SectionState Stack(MainWindowViewModel m) => Status(m.AlignFrames || m.FillGaps || m.ReverseOrder || m.CumulativeEnabled, m.CropToCommonArea || m.CumulativeDirectory.Length > 0 || m.CumulativeFormat != "png" || m.CumulativeEvery != 1);
    private static SectionState Comet(MainWindowViewModel m) => Status(m.CometEnabled, m.CometBothEnds || Different(m.CometLength, 70));
    private static SectionState Noise(SkyNoiseSettings s) => Status(s.Enabled, s.Radius != 2 || Different(s.Strength, 60));
    private static SectionState Reconstruction(MainWindowViewModel m) => Status(m.Advanced.Gaps != GapMethod.Off || m.FillGaps, GapChanged(m.Advanced));
    private static SectionState Output(TimelapseSettings t) => Status(t.Fps != 25 || t.Height != 1080 || RegionChanged(t.Crop), false);
    private static bool Different(double value, double baseline) => Math.Abs(value - baseline) > 1e-9;
    private static bool RegionChanged(ImageRegion r) => Different(r.X, 0) || Different(r.Y, 0) || Different(r.Width, 1) || Different(r.Height, 1);
    private static bool MaskChanged(SkyMask m, double feather) => m.Polygon.Count > 0 || m.Strokes.Count > 0 || m.Inverted || Different(m.Feather, feather);
    private static bool GapChanged(AdvancedSettings a) => Different(a.MaximumGapSeconds, 60) || Different(a.CadenceSeconds, 30);
    private static SectionState Pollution(LightPollutionSettings p) => Status(p.Enabled, Different(p.Strength, 60) || Different(p.SkyExposure, 0) || MaskChanged(p.Mask, .02));
    private static SectionState Cleaning(MainWindowViewModel m) => Status(m.RemoveNonStellarTrails || m.ShowCorrectedPreview,
        m.RemoveStars || !m.UseEndpointsAsReferences || !m.RemoveAircraft || !m.RemoveSatellites || !m.RemoveAsteroids || !m.RemoveUnknownTrails || !m.ShowTrailMask || m.Frames.Any(f => f.Model.Trails.Any(t => !t.IsEnabled)));
    private static SectionState Sky(MainWindowViewModel m)
    {
        bool used = m.Advanced.SkyNoise.Enabled || m.Advanced.LightPollution.Enabled || m.Advanced.Gaps != GapMethod.Off || m.FillGaps || !m.ActiveDevelopment.Sky.IsNeutral || !m.ActiveDevelopment.Ground.IsNeutral;
        return Status(m.Advanced.Improved || (m.Sky.IsDefined && used), MaskChanged(m.Sky, .003));
    }
    private static SectionState Sequence(TimelapseSettings t) => Status(t.Mode != TimelapseMode.Normal || t.First != 1 || t.Last != 0 || t.Step != 1 || t.Reverse, false);
    private static SectionState VideoTrails(MainWindowViewModel m)
    {
        var t = m.Timelapse;
        bool enabled = t.Comet || t.Processing.Improved || t.Processing.Gaps != GapMethod.Off;
        bool changed = t.Window != 30 || enabled || GapChanged(t.Processing) || MaskChanged(m.Sky, .003);
        bool active = (enabled && t.Mode != TimelapseMode.Normal) || (t.Window != 30 && t.Mode == TimelapseMode.Moving);
        return Status(active, changed);
    }
    private static SectionState VideoExposure(TimelapseSettings t) => Status(Different(t.Exposure, 0) || t.Deflicker || t.UsePhotoDevelopment || t.Processing.LightPollution.Enabled,
        t.SmoothingRadius != 10 || RegionChanged(t.Reference) || Pollution(t.Processing.LightPollution) != SectionState.Default);
}
