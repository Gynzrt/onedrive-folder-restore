using System.Globalization;

namespace OneDriveFolderRestore.Core.Text;

public enum Language
{
    English,
    Vietnamese,
}

public static class LanguageDetection
{
    public static Language FromCulture(CultureInfo culture) =>
        culture.TwoLetterISOLanguageName.Equals("vi", StringComparison.OrdinalIgnoreCase) ? Language.Vietnamese : Language.English;

    public static Language Parse(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "vi" or "vn" or "vietnamese" or "tiếng việt" => Language.Vietnamese,
        "en" or "english" => Language.English,
        _ => FromCulture(CultureInfo.CurrentUICulture),
    };
}
