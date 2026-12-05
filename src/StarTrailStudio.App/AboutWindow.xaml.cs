using System.Globalization;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using StarTrailStudio.App.Services;

namespace StarTrailStudio.App;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        var assembly = typeof(AboutWindow).Assembly;
        string version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()!.InformationalVersion.Split('+')[0];
        string author = assembly.GetCustomAttribute<AssemblyCompanyAttribute>()!.Company;
        VersionText.Text = string.Format(CultureInfo.CurrentUICulture, (string)FindResource("AboutVersion"), version);
        AuthorText.Text = string.Format(CultureInfo.CurrentUICulture, (string)FindResource("AboutAuthor"), author);
        string rawVersion;
        try
        {
            rawVersion = RawImageCodec.LibraryVersion ?? (string)FindResource("AboutLibraryUnavailable");
        }
        catch (Exception ex) when (ex is DllNotFoundException or BadImageFormatException or EntryPointNotFoundException)
        {
            rawVersion = (string)FindResource("AboutLibraryUnavailable");
        }
        LibrariesText.Text = string.Format(CultureInfo.CurrentUICulture, (string)FindResource("AboutLibRaw"), rawVersion);
    }

    private void CloseAbout(object sender, RoutedEventArgs e) => Close();

    private void OpenLicense(object sender, RoutedEventArgs e)
    {
        try
        {
            var text = new TextBox
            {
                Text = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "LICENSE")),
                IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(16)
            };
            text.SetResourceReference(Control.BackgroundProperty, "ControlBackgroundBrush");
            text.SetResourceReference(Control.ForegroundProperty, "PrimaryTextBrush");
            text.SetResourceReference(Control.BorderBrushProperty, "BorderBrush");
            text.SetResourceReference(TextBox.CaretBrushProperty, "PrimaryTextBrush");
            AutomationProperties.SetAutomationId(text, "LicenseText");
            var viewer = new Window
            {
                Owner = this, Title = (string)FindResource("AboutLicenseTitle"),
                Width = 700, Height = 560, WindowStartupLocation = WindowStartupLocation.CenterOwner,
                ShowInTaskbar = false, Content = text
            };
            viewer.SetResourceReference(StyleProperty, typeof(Window));
            Dispatcher.BeginInvoke(() => viewer.ShowDialog());
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MessageBox.Show(this, (string)FindResource("AboutLicenseError"), (string)FindResource("AboutLicenseTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
