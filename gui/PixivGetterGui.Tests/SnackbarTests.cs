using System;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using Xunit;

namespace PixivGetterGui.Tests;

public class SnackbarTests
{
    private static readonly string[] SnackbarKeys =
    {
        "snackbar.task_completed",
        "snackbar.task_failed",
        "snackbar.settings_saved",
        "snackbar.auth_result",
    };

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nFiles_ContainAllSnackbarKeys(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in SnackbarKeys)
        {
            Assert.True(
                root.TryGetProperty(key, out _),
                $"Missing i18n key '{key}' in {lang}.json");
        }
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nSnackbarKeys_AreNonEmpty(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in SnackbarKeys)
        {
            if (root.TryGetProperty(key, out var value))
            {
                Assert.False(
                    string.IsNullOrWhiteSpace(value.GetString()),
                    $"i18n key '{key}' in {lang}.json should not be empty");
            }
        }
    }

    [Theory]
    [InlineData("MainWindow.xaml")]
    [InlineData("SettingsWindow.xaml")]
    public void XamlFiles_ContainSnackbarElement(string fileName)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", fileName);
        var xaml = File.ReadAllText(path);
        Assert.Contains("Snackbar", xaml);
        Assert.Contains("MessageQueue", xaml);
    }

    [Fact]
    public void I18nKeyCount_IsConsistentBetweenLanguages()
    {
        var root = ResolveRepositoryRoot();
        var jaPath = Path.Combine(root, "gui", "PixivGetterGui", "Resources", "i18n", "ja.json");
        var enPath = Path.Combine(root, "gui", "PixivGetterGui", "Resources", "i18n", "en.json");

        using var jaDoc = JsonDocument.Parse(File.ReadAllText(jaPath));
        using var enDoc = JsonDocument.Parse(File.ReadAllText(enPath));

        var jaCount = 0;
        var enCount = 0;
        foreach (var _ in jaDoc.RootElement.EnumerateObject()) jaCount++;
        foreach (var _ in enDoc.RootElement.EnumerateObject()) enCount++;

        Assert.Equal(jaCount, enCount);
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
