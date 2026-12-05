using System.Globalization;
using System.Windows;

namespace StarTrailStudio.App.Services;

public sealed class LanguageService
{
    public string CurrentLanguage { get; private set; } = "es";

    public void Apply(string language)
    {
        string normalized = language.Equals("en", StringComparison.OrdinalIgnoreCase) ? "en" : "es";
        ResourceDictionary resources = Application.Current.Resources;
        ResourceDictionary? current = resources.MergedDictionaries.FirstOrDefault(dictionary => dictionary.Source?.OriginalString.Contains("/Resources/Strings.", StringComparison.OrdinalIgnoreCase) == true || dictionary.Source?.OriginalString.StartsWith("Resources/Strings.", StringComparison.OrdinalIgnoreCase) == true);
        var replacement = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/StarTrailStudio;component/Resources/Strings.{normalized}.xaml", UriKind.Absolute)
        };
        if (current is null)
        {
            resources.MergedDictionaries.Insert(0, replacement);
        }
        else
        {
            int index = resources.MergedDictionaries.IndexOf(current);
            resources.MergedDictionaries[index] = replacement;
        }

        CurrentLanguage = normalized;
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(normalized);
    }
}
