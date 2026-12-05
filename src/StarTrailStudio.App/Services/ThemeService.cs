using Microsoft.Win32;
using System.Windows;

namespace StarTrailStudio.App.Services;

public enum ThemePreference
{
    System,
    Light,
    Dark
}

public sealed class ThemeService
{
    public ThemePreference Preference { get; private set; } = ThemePreference.Dark;

    public void Apply(ThemePreference preference)
    {
        Preference = preference;
        ThemePreference effective = preference == ThemePreference.System ? GetSystemTheme() : preference;
        string fileName = effective == ThemePreference.Light ? "Light.xaml" : "Dark.xaml";
        ResourceDictionary resources = Application.Current.Resources;
        ResourceDictionary? current = resources.MergedDictionaries.FirstOrDefault(dictionary => dictionary.Source?.OriginalString.Contains("Themes/", StringComparison.OrdinalIgnoreCase) == true && !dictionary.Source.OriginalString.EndsWith("Base.xaml", StringComparison.OrdinalIgnoreCase));
        var replacement = new ResourceDictionary
        {
            Source = new Uri($"Themes/{fileName}", UriKind.Relative)
        };
        if (current is null)
        {
            resources.MergedDictionaries.Add(replacement);
        }
        else
        {
            int index = resources.MergedDictionaries.IndexOf(current);
            resources.MergedDictionaries[index] = replacement;
        }
    }

    private static ThemePreference GetSystemTheme()
    {
        const string keyPath = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";
        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(keyPath);
        object? value = key?.GetValue("AppsUseLightTheme");
        return value is int lightTheme && lightTheme != 0 ? ThemePreference.Light : ThemePreference.Dark;
    }
}
