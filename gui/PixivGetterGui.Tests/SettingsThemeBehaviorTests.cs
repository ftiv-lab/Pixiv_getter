using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using PixivGetterGui.Services;
using PixivGetterGui.ViewModels;
using Xunit;

namespace PixivGetterGui.Tests;

public class SettingsThemeBehaviorTests
{
    [Fact]
    public async Task ChangingTheme_DoesNotApplyImmediately()
    {
        await RunOnStaAsync(async () =>
        {
            var appliedThemes = new List<bool>();
            var viewModel = CreateViewModel(
                applyTheme: isDark => appliedThemes.Add(isDark),
                runPythonCommandAsync: (_, _, _) => Task.FromResult<string?>("""{"authenticated":false}"""));

            viewModel.IsDarkTheme = !viewModel.IsDarkTheme;

            Assert.Empty(appliedThemes);
            Assert.True(viewModel.IsDirty);

            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task SaveAsync_AppliesThemeAfterSuccessfulSave()
    {
        await RunOnStaAsync(async () =>
        {
            var appliedThemes = new List<bool>();
            var selectedLanguages = new List<string?>();
            string[]? saveArgs = null;

            var viewModel = CreateViewModel(
                applyTheme: isDark => appliedThemes.Add(isDark),
                setLanguage: language => selectedLanguages.Add(language),
                runPythonCommandAsync: (_, _, args) =>
                {
                    if (args.Length > 0 && args[0] == "--config-set")
                    {
                        saveArgs = args;
                        return Task.FromResult<string?>("{}");
                    }

                    if (args.Length > 0 && args[0] == "--auth-status")
                    {
                        return Task.FromResult<string?>("""{"authenticated":false}""");
                    }

                    return Task.FromResult<string?>("{}");
                });

            viewModel.IsDarkTheme = true;

            var result = await viewModel.SaveAsync();

            Assert.True(result);
            Assert.Single(appliedThemes);
            Assert.True(appliedThemes[0]);
            Assert.Single(selectedLanguages);
            Assert.Equal(viewModel.SelectedLanguageCode, selectedLanguages[0]);
            Assert.NotNull(saveArgs);
            Assert.Contains("ui_theme=dark", saveArgs!);
            Assert.False(viewModel.IsDirty);
        });
    }

    [Fact]
    public async Task SaveAsync_DoesNotApplyThemeWhenSaveFails()
    {
        await RunOnStaAsync(async () =>
        {
            var appliedThemes = new List<bool>();
            var selectedLanguages = new List<string?>();

            var viewModel = CreateViewModel(
                applyTheme: isDark => appliedThemes.Add(isDark),
                setLanguage: language => selectedLanguages.Add(language),
                runPythonCommandAsync: (_, _, args) =>
                {
                    if (args.Length > 0 && args[0] == "--config-set")
                    {
                        return Task.FromResult<string?>(null);
                    }

                    return Task.FromResult<string?>("""{"authenticated":false}""");
                });

            viewModel.IsDarkTheme = true;

            var result = await viewModel.SaveAsync();

            Assert.False(result);
            Assert.Empty(appliedThemes);
            Assert.Empty(selectedLanguages);
            Assert.True(viewModel.IsDirty);
        });
    }

    private static SettingsViewModel CreateViewModel(
        Action<bool>? applyTheme = null,
        Action<string?>? setLanguage = null,
        Func<string, string, string[], Task<string?>>? runPythonCommandAsync = null)
    {
        return new SettingsViewModel(
            applyTheme ?? (_ => { }),
            setLanguage ?? (_ => { }),
            runPythonCommandAsync ?? ((_, _, _) => Task.FromResult<string?>("{}")),
            getIsDarkTheme: () => false,
            environmentResolver: new FakeEnvironmentResolver());
    }

    private sealed class FakeEnvironmentResolver : IEnvironmentResolver
    {
        private static readonly string StubRoot = Path.Combine(Path.GetTempPath(), "PixivGetterGui.Tests", "SettingsThemeBehavior");

        public ResolvedPythonEnvironment? ResolvePythonEnvironment()
            => new(StubRoot, Path.Combine(StubRoot, ".venv", "Scripts", "python.exe"), "test");

        public string ResolveWorkingRoot() => StubRoot;
    }

    private static Task RunOnStaAsync(Func<Task> action)
    {
        Exception? exception = null;
        using var done = new ManualResetEventSlim(false);

        var thread = new Thread(() =>
        {
            try
            {
                _ = Dispatcher.CurrentDispatcher;
                action().GetAwaiter().GetResult();
            }
            catch (Exception ex)
            {
                exception = ex;
            }
            finally
            {
                done.Set();
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        done.Wait();

        if (exception is not null)
        {
            ExceptionDispatchInfo.Capture(exception).Throw();
        }

        return Task.CompletedTask;
    }
}
