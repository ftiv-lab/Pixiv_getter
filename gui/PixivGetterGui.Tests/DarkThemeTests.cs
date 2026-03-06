using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace PixivGetterGui.Tests;

public class DarkThemeTests
{
    private static readonly string[] ThemeI18nKeys =
    {
        "settings.button.close",
        "settings.field.theme",
        "settings.theme.dark",
        "settings.theme.toggle_hint",
    };

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nFiles_ContainAllThemeKeys(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in ThemeI18nKeys)
        {
            Assert.True(
                root.TryGetProperty(key, out _),
                $"Missing i18n key '{key}' in {lang}.json");
        }
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nThemeKeys_AreNonEmpty(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in ThemeI18nKeys)
        {
            if (root.TryGetProperty(key, out var value))
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(value.GetString()),
                    $"i18n key '{key}' in {lang}.json should not be empty");
            }
        }
    }

    [Fact]
    public void SettingsWindowXaml_ContainsThemeToggle()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "SettingsWindow.xaml");
        var xaml = File.ReadAllText(path);
        Assert.Contains("IsDarkTheme", xaml);
        Assert.Contains("MaterialDesignSwitchToggleButton", xaml);
    }

    [Fact]
    public void ThemeService_Exists()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Services", "ThemeService.cs");
        Assert.True(File.Exists(path), "ThemeService.cs should exist");

        var code = File.ReadAllText(path);
        Assert.Contains("ApplyTheme", code);
        Assert.Contains("PaletteHelper", code);
        Assert.Contains("BaseTheme.Dark", code);
        Assert.Contains("BaseTheme.Light", code);
    }

    [Fact]
    public void AppXamlCs_AppliesThemeFromConfig()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "App.xaml.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("ApplyThemeFromConfig", code);
        Assert.Contains("EnvironmentResolver.ResolveConfigJsonPath", code);
        Assert.Contains("ui_theme", code);
    }

    [Fact]
    public void ResolveConfigJsonPath_FindsDataConfigJson()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-theme-path-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "gui", "PixivGetterGui", "bin", "Release"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var expectedPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(expectedPath, "{ \"ui_theme\": \"dark\" }");

            var resolvedPath = App.ResolveConfigJsonPath(baseDirectory.FullName);

            Assert.Equal(expectedPath, resolvedPath);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveConfigJsonPath_PrefersDataConfigOverLegacyRootConfig()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-theme-path-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "bin", "Debug"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var expectedPath = Path.Combine(dataDirectory.FullName, "config.json");
            var legacyPath = Path.Combine(repoRoot.FullName, "config.json");

            File.WriteAllText(expectedPath, "{ \"ui_theme\": \"dark\" }");
            File.WriteAllText(legacyPath, "{ \"ui_theme\": \"light\" }");

            var resolvedPath = App.ResolveConfigJsonPath(baseDirectory.FullName);

            Assert.Equal(expectedPath, resolvedPath);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveConfigJsonPath_FallsBackToDataConfigExample()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-theme-path-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var baseDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "bin", "Debug"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var expectedPath = Path.Combine(dataDirectory.FullName, "config.example.json");

            File.WriteAllText(expectedPath, "{ \"ui_theme\": \"dark\" }");

            var resolvedPath = App.ResolveConfigJsonPath(baseDirectory.FullName);

            Assert.Equal(expectedPath, resolvedPath);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("{ \"ui_theme\": \"dark\" }", true)]
    [InlineData("{ \"ui_theme\": \"light\" }", false)]
    [InlineData("{ }", false)]
    public void ShouldApplyDarkTheme_UsesUiThemeFromConfig(string json, bool expected)
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-theme-config-");
        try
        {
            var configPath = Path.Combine(tempRoot.FullName, "config.json");
            File.WriteAllText(configPath, json);

            var shouldApplyDarkTheme = App.ShouldApplyDarkTheme(configPath);

            Assert.Equal(expected, shouldApplyDarkTheme);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void SettingsViewModel_SavesThemeConfig()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "SettingsViewModel.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("ui_theme", code);
        Assert.Contains("IsDarkTheme", code);
    }

    [Fact]
    public void BlueTheme_DoesNotHaveHardcodedSurfaceColors()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Themes", "BlueTheme.xaml");
        var xaml = File.ReadAllText(path);
        // The old hardcoded brushes for surface/background/text should be removed
        Assert.DoesNotContain("x:Key=\"SurfaceBrush\"", xaml);
        Assert.DoesNotContain("x:Key=\"BackgroundBrush\"", xaml);
        Assert.DoesNotContain("x:Key=\"TextPrimaryBrush\"", xaml);
        Assert.DoesNotContain("x:Key=\"TextSecondaryBrush\"", xaml);
    }

    [Fact]
    public void MainWindowXaml_UsesThemeAwareBorderBrush()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "MainWindow.xaml");
        var xaml = File.ReadAllText(path);
        Assert.Contains("MaterialDesignDivider", xaml);
        // Should not have hardcoded #33000000 for task grid header
        Assert.DoesNotContain("TaskGridHeaderBorderBrush", xaml);
    }

    [Fact]
    public void I18nKeyCount_IsConsistentBetweenLanguages()
    {
        var root = ResolveRepositoryRoot();
        var jaPath = Path.Combine(root, "gui", "PixivGetterGui", "Resources", "i18n", "ja.json");
        var enPath = Path.Combine(root, "gui", "PixivGetterGui", "Resources", "i18n", "en.json");

        using var jaDoc = JsonDocument.Parse(File.ReadAllText(jaPath));
        using var enDoc = JsonDocument.Parse(File.ReadAllText(enPath));

        var jaKeys = jaDoc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(k => k).ToList();
        var enKeys = enDoc.RootElement.EnumerateObject().Select(p => p.Name).OrderBy(k => k).ToList();

        Assert.Equal(jaKeys.Count, enKeys.Count);
        Assert.Equal(jaKeys, enKeys);
    }

    private static string ResolveRepositoryRoot()
    {
        var cursor = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 12 && cursor is not null; i++)
        {
            var pyproject = Path.Combine(cursor.FullName, "pyproject.toml");
            var guiDir = Path.Combine(cursor.FullName, "gui", "PixivGetterGui");
            if (File.Exists(pyproject) && Directory.Exists(guiDir))
            {
                return cursor.FullName;
            }

            cursor = cursor.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate repository root from test base directory.");
    }
}
