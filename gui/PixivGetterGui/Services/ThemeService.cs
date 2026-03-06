using MaterialDesignThemes.Wpf;

namespace PixivGetterGui.Services;

/// <summary>
/// Applies light/dark theme via MaterialDesign's PaletteHelper.
/// </summary>
internal static class ThemeService
{
    private static readonly PaletteHelper PaletteHelper = new();

    public static bool IsDarkTheme
    {
        get
        {
            var theme = PaletteHelper.GetTheme();
            return theme.GetBaseTheme() == BaseTheme.Dark;
        }
    }

    public static void ApplyTheme(bool isDark)
    {
        var theme = PaletteHelper.GetTheme();
        theme.SetBaseTheme(isDark ? BaseTheme.Dark : BaseTheme.Light);
        PaletteHelper.SetTheme(theme);
    }
}
