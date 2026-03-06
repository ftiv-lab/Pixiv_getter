using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace PixivGetterGui.Tests;

public class HelpTests
{
    private static readonly string[] HelpI18nKeys =
    {
        "main.tooltip.help",
        "main.automation.help",
    };

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void HelpHtmlFile_Exists(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "help", lang, "index.html");
        Assert.True(File.Exists(path), $"Help file should exist: {path}");
    }

    [Fact]
    public void SharedCss_Exists()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "help", "shared", "style.css");
        Assert.True(File.Exists(path), "Shared CSS should exist");
    }

    [Fact]
    public void SharedCss_SupportsDarkTheme()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "help", "shared", "style.css");
        var css = File.ReadAllText(path);
        Assert.Contains("prefers-color-scheme: dark", css);
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void HelpHtml_ReferencesSharedCss(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "help", lang, "index.html");
        var html = File.ReadAllText(path);
        Assert.Contains("../shared/style.css", html);
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void HelpHtml_ContainsAllSections(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "help", lang, "index.html");
        var html = File.ReadAllText(path);

        Assert.Contains("id=\"about\"", html);
        Assert.Contains("id=\"setup\"", html);
        Assert.Contains("id=\"basic\"", html);
        Assert.Contains("id=\"modes\"", html);
        Assert.Contains("id=\"settings\"", html);
        Assert.Contains("id=\"dnd\"", html);
        Assert.Contains("id=\"troubleshooting\"", html);
        Assert.Contains("id=\"license\"", html);
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nFiles_ContainHelpKeys(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in HelpI18nKeys)
        {
            Assert.True(
                root.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                $"Missing or empty i18n key '{key}' in {lang}.json");
        }
    }

    [Fact]
    public void MainWindowXaml_ContainsHelpButton()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "MainWindow.xaml");
        var xaml = File.ReadAllText(path);
        Assert.Contains("OpenHelpCommand", xaml);
        Assert.Contains("HelpCircleOutline", xaml);
    }

    [Fact]
    public void MainViewModel_HasOpenHelpCommand()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "MainViewModel.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("OpenHelpCommand", code);
        Assert.Contains("OpenHelp", code);
    }

    [Fact]
    public void Csproj_CopiesHelpFiles()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "PixivGetterGui.csproj");
        var csproj = File.ReadAllText(path);
        Assert.Contains("Resources\\help\\**", csproj);
        Assert.Contains("PreserveNewest", csproj);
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
