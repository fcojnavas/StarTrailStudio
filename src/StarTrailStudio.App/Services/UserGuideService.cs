using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;

namespace StarTrailStudio.App.Services;

internal static class UserGuideService
{
    internal static string UserGuidePath => Path.Combine(AppContext.BaseDirectory, "docs",
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName == "es" ? "GUIA_USUARIO.es.html" : "USER_GUIDE.en.html");

    internal static void Open(Window owner)
    {
        try
        {
            if (!File.Exists(UserGuidePath)) { throw new FileNotFoundException(); }
            Process.Start(new ProcessStartInfo(UserGuidePath) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            MessageBox.Show(owner, (string)owner.FindResource("AboutGuideError"), (string)owner.FindResource("UserGuideTitle"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }
}
