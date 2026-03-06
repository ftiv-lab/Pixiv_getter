using System;
using System.IO;
using System.Linq;
using System.Text.Json;
using Xunit;

namespace PixivGetterGui.Tests;

public class HistoryTests
{
    private static readonly string[] HistoryI18nKeys =
    {
        "main.tooltip.history",
        "main.automation.history",
        "history.window_title",
        "history.title",
        "history.search_hint",
        "history.col.id",
        "history.col.date",
        "history.col.action",
        "history.open_in_pixiv",
        "history.total",
        "history.filtered",
        "history.status.loading",
        "history.status.empty",
        "history.status.loaded",
        "history.status.load_failed",
        "history.button.close",
    };

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nFiles_ContainHistoryKeys(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in HistoryI18nKeys)
        {
            Assert.True(
                root.TryGetProperty(key, out var val) && !string.IsNullOrWhiteSpace(val.GetString()),
                $"Missing or empty i18n key '{key}' in {lang}.json");
        }
    }

    [Theory]
    [InlineData("ja")]
    [InlineData("en")]
    public void I18nFiles_HistoryKeys_AreNonEmpty(string lang)
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Resources", "i18n", $"{lang}.json");
        var json = File.ReadAllText(path);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        foreach (var key in HistoryI18nKeys)
        {
            Assert.True(root.TryGetProperty(key, out var val), $"Key missing: {key}");
            Assert.False(string.IsNullOrWhiteSpace(val.GetString()), $"Key empty: {key}");
        }
    }

    [Fact]
    public void MainWindowXaml_ContainsHistoryButton()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "MainWindow.xaml");
        var xaml = File.ReadAllText(path);
        Assert.Contains("OnHistoryClick", xaml);
        Assert.Contains("Kind=\"History\"", xaml);
    }

    [Fact]
    public void MainWindowCs_ContainsHistoryHandler()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "MainWindow.xaml.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("OnHistoryClick", code);
        Assert.Contains("HistoryWindow", code);
    }

    [Fact]
    public void HistoryWindowXaml_Exists()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "HistoryWindow.xaml");
        Assert.True(File.Exists(path), $"HistoryWindow.xaml should exist: {path}");
    }

    [Fact]
    public void HistoryWindowCs_Exists()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "HistoryWindow.xaml.cs");
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void HistoryViewModel_Exists()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "HistoryViewModel.cs");
        Assert.True(File.Exists(path));
    }

    [Fact]
    public void HistoryViewModel_HasOpenInPixivCommand()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "HistoryViewModel.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("OpenInPixivCommand", code);
        Assert.Contains("OpenInPixiv", code);
    }

    [Fact]
    public void HistoryViewModel_HasFilterSupport()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "HistoryViewModel.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("FilterText", code);
        Assert.Contains("FilterPredicate", code);
        Assert.Contains("ItemsView", code);
    }

    [Fact]
    public void HistoryViewModel_LoadsAsynchronouslyAndExposesStatus()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "HistoryViewModel.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("LoadHistoryAsync", code);
        Assert.Contains("Task.Run", code);
        Assert.Contains("StatusMessage", code);
    }

    [Fact]
    public void HistoryViewModel_UsesUrlInjectionPrevention()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "ViewModels", "HistoryViewModel.cs");
        var code = File.ReadAllText(path);
        // Only numeric IDs are used in URL
        Assert.Contains("artworks/{id}", code);
        Assert.Contains("id <= 0", code);
    }

    [Fact]
    public void HistoryWindowXaml_ContainsVirtualization()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "HistoryWindow.xaml");
        var xaml = File.ReadAllText(path);
        Assert.Contains("IsVirtualizing", xaml);
        Assert.Contains("Recycling", xaml);
    }

    [Fact]
    public void HistoryWindowXaml_ContainsDataGrid()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "HistoryWindow.xaml");
        var xaml = File.ReadAllText(path);
        Assert.Contains("DataGrid", xaml);
        Assert.Contains("IllustId", xaml);
        Assert.Contains("DownloadedAtDisplay", xaml);
    }

    [Fact]
    public void HistoryEntryModel_Exists()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Models", "HistoryEntry.cs");
        Assert.True(File.Exists(path));
        var code = File.ReadAllText(path);
        Assert.Contains("IllustId", code);
        Assert.Contains("DownloadedAt", code);
        Assert.Contains("DownloadedAtDisplay", code);
    }

    [Fact]
    public void RelayCommand_HasGenericVersion()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "Commands", "RelayCommand.cs");
        var code = File.ReadAllText(path);
        Assert.Contains("RelayCommand<T>", code);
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

    [Fact]
    public void PythonHistory_HasTimestampSupport()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "src", "pixiv_getter", "history.py");
        var code = File.ReadAllText(path);
        Assert.Contains("load_history_entries", code);
        Assert.Contains("downloaded_at", code);
        Assert.Contains("history_entries", code);
    }

    [Fact]
    public void PythonGetter_HasHistoryGetCommand()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "src", "pixiv_getter", "getter.py");
        var code = File.ReadAllText(path);
        Assert.Contains("--history-get", code);
        Assert.Contains("history_get", code);
    }

    [Fact]
    public void PythonI18n_HasHistoryGetHelp()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "src", "pixiv_getter", "i18n.py");
        var code = File.ReadAllText(path);
        Assert.Contains("cli.help.history_get", code);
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
