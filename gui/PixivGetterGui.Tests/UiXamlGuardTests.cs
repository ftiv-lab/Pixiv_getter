using System;
using System.IO;
using System.Text.RegularExpressions;
using Xunit;

namespace PixivGetterGui.Tests;

public class UiXamlGuardTests
{
    [Fact]
    public void WindowXamlTemplates_DoNotNestTemplateSetterInTemplateTriggers()
    {
        // Guard against XAML parse/runtime error:
        // "Cannot set 'Template' property in current element Template."
        var invalidPattern = new Regex(
            @"<ControlTemplate\.Triggers>[\s\S]*<Setter\s+Property=""Template""",
            RegexOptions.Compiled);

        var xamlFiles = new[]
        {
            "MainWindow.xaml",
            "SettingsWindow.xaml",
            "AboutWindow.xaml",
        };

        foreach (var fileName in xamlFiles)
        {
            var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", fileName);
            var xaml = File.ReadAllText(path);
            Assert.False(
                invalidPattern.IsMatch(xaml),
                $"{fileName} contains a Template setter inside ControlTemplate.Triggers, which can break startup.");
        }
    }

    [Fact]
    public void AppOnStartup_RegistersGlobalExceptionHandlersBeforeBaseStartup()
    {
        var path = Path.Combine(ResolveRepositoryRoot(), "gui", "PixivGetterGui", "App.xaml.cs");
        var code = File.ReadAllText(path);

        var uiHandlerIndex = code.IndexOf("DispatcherUnhandledException +=", StringComparison.Ordinal);
        var bgHandlerIndex = code.IndexOf("AppDomain.CurrentDomain.UnhandledException +=", StringComparison.Ordinal);
        var baseStartupIndex = code.IndexOf("base.OnStartup(e);", StringComparison.Ordinal);

        Assert.True(uiHandlerIndex >= 0, "UI exception handler registration not found.");
        Assert.True(bgHandlerIndex >= 0, "Background exception handler registration not found.");
        Assert.True(baseStartupIndex >= 0, "base.OnStartup(e) call not found.");

        Assert.True(
            uiHandlerIndex < baseStartupIndex && bgHandlerIndex < baseStartupIndex,
            "Exception handlers should be registered before base.OnStartup(e) to capture startup failures.");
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
