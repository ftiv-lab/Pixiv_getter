using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using PixivGetterGui.Services;
using PixivGetterGui.ViewModels;

namespace PixivGetterGui.Tests;

public class SettingsWindowBehaviorTests
{
    [Fact]
    public void CloseButton_DoesNotSaveOrApplyDirtySettings()
    {
        WpfTestHost.Run(() =>
        {
            var appliedThemes = new List<bool>();
            var selectedLanguages = new List<string?>();
            var pythonCalls = new List<string[]>();

            var viewModel = new SettingsViewModel(
                applyTheme: isDark => appliedThemes.Add(isDark),
                setLanguage: language => selectedLanguages.Add(language),
                runPythonCommandAsync: (_, _, args) =>
                {
                    pythonCalls.Add(args);
                    return Task.FromResult<string?>("{}");
                },
                getIsDarkTheme: () => false,
                environmentResolver: new FakeEnvironmentResolver());

            var window = new SettingsWindow(viewModel, autoLoadSettings: false);
            viewModel.IsDarkTheme = true;

            Assert.True(viewModel.IsDirty);

            var closeHandler = typeof(SettingsWindow).GetMethod("OnCloseClick", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.NotNull(closeHandler);
            closeHandler!.Invoke(window, new object?[] { window, new RoutedEventArgs() });

            Assert.Empty(appliedThemes);
            Assert.Empty(selectedLanguages);
            Assert.Empty(pythonCalls);
            Assert.True(viewModel.IsDirty);
        });
    }

    private sealed class FakeEnvironmentResolver : IEnvironmentResolver
    {
        private static readonly string StubRoot = Path.Combine(Path.GetTempPath(), "PixivGetterGui.Tests", "SettingsWindowBehavior");

        public ResolvedPythonEnvironment? ResolvePythonEnvironment()
            => new(StubRoot, Path.Combine(StubRoot, ".venv", "Scripts", "python.exe"), "test");

        public string ResolveWorkingRoot() => StubRoot;
    }
}
