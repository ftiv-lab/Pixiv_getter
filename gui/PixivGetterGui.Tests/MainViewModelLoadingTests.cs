using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using PixivGetterGui.Services;
using PixivGetterGui.ViewModels;
using Xunit;

namespace PixivGetterGui.Tests;

[Collection("GuiDiagnosticsObserver")]
public class MainViewModelLoadingTests
{
    [Fact]
    public async Task InitialSettingsLoad_DisablesCommandsUntilCompleted()
    {
        await RunOnStaAsync(async () =>
        {
            var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var viewModel = new MainViewModel(
                new PythonRunner(),
                loadConfigJsonAsync: async () => await gate.Task
            );

            Assert.True(viewModel.IsSettingsLoading);
            Assert.False(viewModel.IsSettingsReady);
            Assert.False(viewModel.AddTaskCommand.CanExecute(null));
            Assert.False(viewModel.StartCommand.CanExecute(null));
            Assert.False(viewModel.StartQueueCommand.CanExecute(null));

            gate.SetResult("""
                {
                  "speed": "slow",
                  "retry_count": 5,
                  "default_limit": 11,
                  "dry_run": false
                }
                """);

            await viewModel.WaitForSettingsLoadAsync();

            Assert.False(viewModel.IsSettingsLoading);
            Assert.True(viewModel.IsSettingsReady);
            Assert.Equal("slow", viewModel.SelectedSpeed);
            Assert.Equal(5, viewModel.RetryCount);
            Assert.Equal(11, viewModel.Limit);
            Assert.False(viewModel.IsDryRun);
            Assert.True(viewModel.AddTaskCommand.CanExecute(null));
            Assert.True(viewModel.StartCommand.CanExecute(null));
        });
    }

    [Fact]
    public async Task ManualSettingsReload_TogglesLoadingStateAndReenablesCommands()
    {
        await RunOnStaAsync(async () =>
        {
            var gate = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
            var viewModel = new MainViewModel(
                new PythonRunner(),
                loadConfigJsonAsync: async () => await gate.Task,
                autoLoadSettings: false
            );

            Assert.False(viewModel.IsSettingsLoading);
            Assert.True(viewModel.IsSettingsReady);
            Assert.True(viewModel.AddTaskCommand.CanExecute(null));

            var loadTask = viewModel.LoadSettingsFromConfigAsync();

            Assert.True(viewModel.IsSettingsLoading);
            Assert.False(viewModel.IsSettingsReady);
            Assert.False(viewModel.AddTaskCommand.CanExecute(null));
            Assert.False(viewModel.StartCommand.CanExecute(null));

            gate.SetResult("""
                {
                  "speed": "fast",
                  "dry_run": true
                }
                """);

            await loadTask;

            Assert.False(viewModel.IsSettingsLoading);
            Assert.True(viewModel.IsSettingsReady);
            Assert.Equal("fast", viewModel.SelectedSpeed);
            Assert.True(viewModel.IsDryRun);
            Assert.True(viewModel.AddTaskCommand.CanExecute(null));
            Assert.True(viewModel.StartCommand.CanExecute(null));
        });
    }

    [Fact]
    public async Task InvalidConfigJson_WritesDiagnosticsEntry()
    {
        await RunOnStaAsync(async () =>
        {
            (string Level, string Area, string Message, Exception? Exception)? captured = null;
            GuiDiagnostics.Observer = (level, area, message, ex) =>
            {
                if (string.Equals(area, "Main.SettingsLoad", StringComparison.Ordinal))
                {
                    captured = (level, area, message, ex);
                }
            };

            try
            {
                var viewModel = new MainViewModel(
                    new PythonRunner(),
                    loadConfigJsonAsync: () => Task.FromResult<string?>("{ not-json }"),
                    autoLoadSettings: false);

                await viewModel.LoadSettingsFromConfigAsync();

                Assert.NotNull(captured);
                Assert.Equal("WARN", captured?.Level);
                Assert.Equal("Main.SettingsLoad", captured?.Area);
                Assert.Contains("Failed to parse GUI settings", captured?.Message);
                Assert.NotNull(captured?.Exception);
            }
            finally
            {
                GuiDiagnostics.Observer = null;
            }
        });
    }

    [Fact]
    public async Task MissingPythonDuringSettingsLoad_WritesDiagnosticsEntry()
    {
        await RunOnStaAsync(async () =>
        {
            (string Level, string Area, string Message, Exception? Exception)? captured = null;
            GuiDiagnostics.Observer = (level, area, message, ex) =>
            {
                if (string.Equals(area, "Main.SettingsLoadPython", StringComparison.Ordinal))
                {
                    captured = (level, area, message, ex);
                }
            };

            try
            {
                var viewModel = new MainViewModel(
                    new PythonRunner(),
                    autoLoadSettings: false,
                    environmentResolver: new MissingPythonEnvironmentResolver());

                await viewModel.LoadSettingsFromConfigAsync();

                Assert.NotNull(captured);
                Assert.Equal("WARN", captured?.Level);
                Assert.Equal("Main.SettingsLoadPython", captured?.Area);
                Assert.Contains("Python runtime not found", captured?.Message);
                Assert.Null(captured?.Exception);
            }
            finally
            {
                GuiDiagnostics.Observer = null;
            }
        });
    }

    [Fact]
    public async Task RunBookmarksDryRunWithoutPython_ExitsWithDiagnostics()
    {
        await RunOnStaAsync(async () =>
        {
            (string Level, string Area, string Message, Exception? Exception)? captured = null;
            GuiDiagnostics.Observer = (level, area, message, ex) =>
            {
                if (string.Equals(area, "Main.BuildRequest", StringComparison.Ordinal))
                {
                    captured = (level, area, message, ex);
                }
            };

            try
            {
                var viewModel = new MainViewModel(
                    new PythonRunner(),
                    autoLoadSettings: false,
                    environmentResolver: new MissingPythonEnvironmentResolver());

                var exitCode = await viewModel.RunBookmarksDryRunAsync(limit: 5);

                Assert.Equal(2, exitCode);
                Assert.NotNull(captured);
                Assert.Equal("WARN", captured?.Level);
                Assert.Equal("Main.BuildRequest", captured?.Area);
                Assert.Contains("Python runtime not found", captured?.Message);
            }
            finally
            {
                GuiDiagnostics.Observer = null;
            }
        });
    }

    private sealed class MissingPythonEnvironmentResolver : IEnvironmentResolver
    {
        public ResolvedPythonEnvironment? ResolvePythonEnvironment() => null;

        public string ResolveWorkingRoot() => Path.Combine(Path.GetTempPath(), "PixivGetterGui.Tests", "MainViewModelLoading");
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
