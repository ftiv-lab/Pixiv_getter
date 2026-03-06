using System;
using System.IO;
using System.Runtime.ExceptionServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using PixivGetterGui.Services;
using PixivGetterGui.ViewModels;

namespace PixivGetterGui.Tests;

[Collection("GuiDiagnosticsObserver")]
public class SettingsDiagnosticsTests
{
    [Fact]
    public async Task LoadAsync_InvalidConfigJson_WritesDiagnosticsEntry()
    {
        await RunOnStaAsync(async () =>
        {
            (string Level, string Area, string Message, Exception? Exception)? captured = null;
            GuiDiagnostics.Observer = (level, area, message, ex) =>
            {
                if (string.Equals(area, "Settings.Load", StringComparison.Ordinal))
                {
                    captured = (level, area, message, ex);
                }
            };

            try
            {
                var viewModel = CreateViewModel((_, _, args) =>
                {
                    if (args.Length > 0 && args[0] == "--config-get")
                    {
                        return Task.FromResult<string?>("{ not-json }");
                    }

                    return Task.FromResult<string?>("""{"authenticated":false}""");
                });

                await viewModel.LoadAsync();

                Assert.NotNull(captured);
                Assert.Equal("WARN", captured?.Level);
                Assert.Equal("Settings.Load", captured?.Area);
                Assert.Contains("Failed to parse settings", captured?.Message);
                Assert.NotNull(captured?.Exception);
            }
            finally
            {
                GuiDiagnostics.Observer = null;
            }
        });
    }

    [Fact]
    public async Task LoadAsync_InvalidAuthJson_WritesDiagnosticsEntry()
    {
        await RunOnStaAsync(async () =>
        {
            (string Level, string Area, string Message, Exception? Exception)? captured = null;
            GuiDiagnostics.Observer = (level, area, message, ex) =>
            {
                if (string.Equals(area, "Settings.AuthStatus", StringComparison.Ordinal))
                {
                    captured = (level, area, message, ex);
                }
            };

            try
            {
                var viewModel = CreateViewModel((_, _, args) =>
                {
                    if (args.Length > 0 && args[0] == "--auth-status")
                    {
                        return Task.FromResult<string?>("{ not-json }");
                    }

                    return Task.FromResult<string?>("{}");
                });

                await viewModel.LoadAsync();

                Assert.NotNull(captured);
                Assert.Equal("WARN", captured?.Level);
                Assert.Equal("Settings.AuthStatus", captured?.Area);
                Assert.Contains("authentication status", captured?.Message);
                Assert.NotNull(captured?.Exception);
            }
            finally
            {
                GuiDiagnostics.Observer = null;
            }
        });
    }

    private static SettingsViewModel CreateViewModel(Func<string, string, string[], Task<string?>> runPythonCommandAsync)
    {
        return new SettingsViewModel(
            _ => { },
            _ => { },
            runPythonCommandAsync,
            getIsDarkTheme: () => false,
            environmentResolver: new FakeEnvironmentResolver());
    }

    private sealed class FakeEnvironmentResolver : IEnvironmentResolver
    {
        private static readonly string StubRoot = Path.Combine(Path.GetTempPath(), "PixivGetterGui.Tests", "SettingsDiagnostics");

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
