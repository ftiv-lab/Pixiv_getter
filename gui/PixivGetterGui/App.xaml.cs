using System;
using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Threading;
using PixivGetterGui.Localization;
using PixivGetterGui.Services;

namespace PixivGetterGui;

public partial class App : Application
{
    protected override void OnStartup(StartupEventArgs e)
    {
        // Global exception handler for unhandled exceptions on the UI thread
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        // Global exception handler for unhandled exceptions on background threads
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;

        ApplyThemeFromConfig();

        base.OnStartup(e);
    }

    private static void ApplyThemeFromConfig()
    {
        try
        {
            _ = ApplyThemeFromConfig(baseDirectory: AppContext.BaseDirectory, applyTheme: ThemeService.ApplyTheme);
        }
        catch (Exception ex)
        {
            GuiDiagnostics.LogWarning("App.ThemePreload", "Failed to apply theme during startup.", ex);
        }
    }

    internal static bool ApplyThemeFromConfig(string? baseDirectory, Action<bool> applyTheme)
    {
        ArgumentNullException.ThrowIfNull(applyTheme);

        var configPath = ResolveConfigJsonPath(baseDirectory);
        if (!ShouldApplyDarkTheme(configPath))
        {
            return false;
        }

        applyTheme(true);
        return true;
    }

    internal static bool ShouldApplyDarkTheme(string? configPath)
    {
        if (string.IsNullOrWhiteSpace(configPath) || !File.Exists(configPath))
        {
            return false;
        }

        using var doc = JsonDocument.Parse(File.ReadAllText(configPath));
        return doc.RootElement.TryGetProperty("ui_theme", out var theme)
               && theme.ValueKind == JsonValueKind.String
               && string.Equals(theme.GetString(), "dark", StringComparison.OrdinalIgnoreCase);
    }

    internal static string? ResolveConfigJsonPath(string? baseDirectory = null)
    {
        return EnvironmentResolver.ResolveConfigJsonPath(baseDirectory ?? AppContext.BaseDirectory);
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        LogCrash(e.Exception);
        MessageBox.Show(
            LocalizationService.Instance.Format("app.error.unexpected.body", e.Exception.Message),
            LocalizationService.Instance.Tr("app.error.unexpected.title"),
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
        {
            LogCrash(ex);
        }
    }

    private static void LogCrash(Exception ex)
    {
        GuiDiagnostics.LogError("App.UnhandledException", "Unhandled exception reached application boundary.", ex);

        try
        {
            var logMessage = $"[{DateTime.Now:O}] Unhandled exception{Environment.NewLine}{ex}";
            var logFile = GuiDiagnostics.ResolveCrashLogPath();
            File.WriteAllText(logFile, logMessage);
        }
        catch (Exception logEx)
        {
            GuiDiagnostics.LogError("App.CrashLog", "Failed to write dedicated crash log.", logEx);
        }
    }
}
