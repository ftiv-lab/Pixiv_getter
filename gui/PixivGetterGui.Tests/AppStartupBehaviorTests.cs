using System;
using System.Collections.Generic;
using System.IO;
using PixivGetterGui.Services;

namespace PixivGetterGui.Tests;

public class AppStartupBehaviorTests
{
    [Fact]
    public void ApplyThemeFromConfig_AppliesDarkThemeWhenConfigRequestsIt()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-app-theme-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var appliedThemes = new List<bool>();
            var configPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(configPath, """{ "ui_theme": "dark" }""");

            var applied = App.ApplyThemeFromConfig(repoRoot.FullName, isDark => appliedThemes.Add(isDark));

            Assert.True(applied);
            Assert.Equal(new[] { true }, appliedThemes);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ApplyThemeFromConfig_DoesNotApplyThemeWhenConfigIsMissingOrLight()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-app-theme-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var appliedThemes = new List<bool>();
            var configPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(configPath, """{ "ui_theme": "light" }""");

            var applied = App.ApplyThemeFromConfig(repoRoot.FullName, isDark => appliedThemes.Add(isDark));

            Assert.False(applied);
            Assert.Empty(appliedThemes);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ApplyThemeFromConfig_FallsBackToExampleConfigWhenRuntimeConfigIsMissing()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-app-theme-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var appliedThemes = new List<bool>();
            var configPath = Path.Combine(dataDirectory.FullName, "config.example.json");

            File.WriteAllText(configPath, """{ "ui_theme": "dark" }""");

            var applied = App.ApplyThemeFromConfig(repoRoot.FullName, isDark => appliedThemes.Add(isDark));

            Assert.True(applied);
            Assert.Equal(new[] { true }, appliedThemes);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }

    [Fact]
    public void ResolveConfigJsonPath_UsesEnvironmentResolverRules()
    {
        var tempRoot = Directory.CreateTempSubdirectory("pixivgetter-app-theme-");
        try
        {
            var repoRoot = Directory.CreateDirectory(Path.Combine(tempRoot.FullName, "repo"));
            var nestedBase = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "gui", "PixivGetterGui", "bin", "Release"));
            var dataDirectory = Directory.CreateDirectory(Path.Combine(repoRoot.FullName, "data"));
            var configPath = Path.Combine(dataDirectory.FullName, "config.json");

            File.WriteAllText(configPath, "{}");

            var resolvedPath = App.ResolveConfigJsonPath(nestedBase.FullName);
            var resolverPath = EnvironmentResolver.ResolveConfigJsonPath(nestedBase.FullName);

            Assert.Equal(configPath, resolvedPath);
            Assert.Equal(resolvedPath, resolverPath);
        }
        finally
        {
            tempRoot.Delete(recursive: true);
        }
    }
}
