namespace PixivGetterGui.Localization;

public static class LanguageCode
{
    public const string Japanese = "ja";
    public const string English = "en";

    public static string Normalize(string? code)
    {
        var lowered = code?.Trim().ToLowerInvariant();
        return lowered switch
        {
            English => English,
            Japanese => Japanese,
            _ => Japanese,
        };
    }
}
