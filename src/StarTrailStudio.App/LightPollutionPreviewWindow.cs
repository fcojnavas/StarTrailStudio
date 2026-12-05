using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StarTrailStudio.App;

public sealed class LightPollutionPreviewWindow : Window
{
    public LightPollutionPreviewWindow(BitmapSource original, BitmapSource corrected)
    {
        bool spanish = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        Title = spanish ? "Contaminación lumínica · primera toma" : "Light pollution · first frame";
        Width = 1200;
        Height = 700;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "PanelBackgroundBrush");
        SetResourceReference(ForegroundProperty, "PrimaryTextBrush");
        var grid = new Grid { Margin = new Thickness(12) };
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        grid.ColumnDefinitions.Add(new ColumnDefinition());
        AddImage(grid, original, spanish ? "Antes" : "Before", 0);
        AddImage(grid, corrected, spanish ? "Después · intensidad seleccionada" : "After · selected strength", 1);
        Content = grid;
    }

    private static void AddImage(Grid grid, BitmapSource source, string title, int column)
    {
        var panel = new DockPanel { Margin = new Thickness(6) };
        var heading = new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) };
        DockPanel.SetDock(heading, Dock.Top);
        panel.Children.Add(heading);
        panel.Children.Add(new Image { Source = source, Stretch = Stretch.Uniform });
        Grid.SetColumn(panel, column);
        grid.Children.Add(panel);
    }
}
