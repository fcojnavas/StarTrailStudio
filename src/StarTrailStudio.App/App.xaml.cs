using System.IO;
using System.Windows;
using StarTrailStudio.App.Services;
using StarTrailStudio.App.ViewModels;

namespace StarTrailStudio.App;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        var themeService = new ThemeService();
        themeService.Apply(ThemePreference.Dark);
        var viewModel = new MainWindowViewModel(new WpfImageCodec(), new DialogService(), new ProjectSessionService(), themeService, new LanguageService());
        var window = new MainWindow
        {
            DataContext = viewModel
        };
        MainWindow = window;
        window.Show();
        await viewModel.OfferRecoveryAsync();
        if (e.Args.Length == 1 && string.Equals(Path.GetExtension(e.Args[0]), ".stproj", StringComparison.OrdinalIgnoreCase))
        {
            await viewModel.OpenProjectFileAsync(Path.GetFullPath(e.Args[0]));
        }

    }

    private static void OnDispatcherUnhandledException(object sender, System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
    {
        string logDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StarTrail Studio", "Logs");
        Directory.CreateDirectory(logDirectory);
        File.AppendAllText(Path.Combine(logDirectory, "startrail-studio.log"), $"{DateTimeOffset.Now:O}{Environment.NewLine}{e.Exception}{Environment.NewLine}{Environment.NewLine}");
        var errorDialog = new ErrorDialog(e.Exception);
        errorDialog.ShowDialog();
        e.Handled = true;
        if (Current.MainWindow?.IsVisible != true)
        {
            Current.Shutdown(-1);
        }
    }
}
