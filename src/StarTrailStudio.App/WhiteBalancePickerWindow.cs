using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StarTrailStudio.App;

public sealed class WhiteBalancePickerWindow : Window
{
    public Point Selected { get; private set; }
    public WhiteBalancePickerWindow(BitmapSource source)
    {
        bool es = System.Globalization.CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es";
        Title = es ? "Selecciona una zona gris neutra · Esc para cancelar" : "Select a neutral gray area · Esc to cancel";
        Width = 1000; Height = 720;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetResourceReference(BackgroundProperty, "WindowBackgroundBrush");
        var image = new Image { Source = source, Stretch = Stretch.Uniform, Cursor = Cursors.Cross, Margin = new Thickness(12) };
        Content = image;
        image.MouseLeftButtonDown += (_, e) =>
        {
            var point = e.GetPosition(image);
            double scale = Math.Min(image.ActualWidth / source.PixelWidth, image.ActualHeight / source.PixelHeight);
            double w = source.PixelWidth * scale, h = source.PixelHeight * scale;
            double x = (point.X - (image.ActualWidth - w) / 2) / w, y = (point.Y - (image.ActualHeight - h) / 2) / h;
            if (x is < 0 or > 1 || y is < 0 or > 1) { return; }
            Selected = new(x, y);
            DialogResult = true;
        };
        KeyDown += (_, e) => { if (e.Key == Key.Escape) { DialogResult = false; } };
    }
}
