using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using PixivGetterGui.Commands;
using PixivGetterGui.Localization;
using PixivGetterGui.Services;

namespace PixivGetterGui.ViewModels;

public sealed record LanguageOption(string Code, string DisplayName);

public sealed class SettingsViewModel : ObservableObject
{
    private readonly Action<bool> _applyTheme;
    private readonly IEnvironmentResolver _environmentResolver;
    private readonly Action<string?> _setLanguage;
    private readonly Func<string, string, string[], Task<string?>> _runPythonCommandAsync;
    private string _downloadDir = "downloads";
    private string _defaultSpeed = "normal";
    private int _defaultRetryCount = 3;
    private int _defaultLimit = 5;
    private bool _dryRun = true;
    private string _authStatus = LocalizationService.Instance.Tr("vm.auth.checking");
    private bool _isAuthenticated;
    private bool _isDirty;
    private bool _isDarkTheme;
    private string _statusMessage = string.Empty;
    private string _selectedLanguageCode = LocalizationService.Instance.CurrentLanguage;

    public SettingsViewModel()
        : this(ThemeService.ApplyTheme, LocalizationService.Instance.SetLanguage, RunPythonCommandAsync, () => ThemeService.IsDarkTheme)
    {
    }

    internal SettingsViewModel(
        Action<bool> applyTheme,
        Action<string?> setLanguage,
        Func<string, string, string[], Task<string?>> runPythonCommandAsync,
        Func<bool>? getIsDarkTheme = null,
        IEnvironmentResolver? environmentResolver = null)
    {
        _applyTheme = applyTheme;
        _environmentResolver = environmentResolver ?? new EnvironmentResolver();
        _setLanguage = setLanguage;
        _runPythonCommandAsync = runPythonCommandAsync;
        _isDarkTheme = getIsDarkTheme?.Invoke() ?? false;
        LanguageOptions = new ObservableCollection<LanguageOption>
        {
            new(LanguageCode.Japanese, "日本語"),
            new(LanguageCode.English, "English"),
        };

        SaveCommand = new RelayCommand(async () => await SaveAsync(), () => IsDirty);
        CheckAuthCommand = new RelayCommand(async () =>
        {
            await CheckAuthAsync();
            MessageQueue.Enqueue(Tf("snackbar.auth_result", AuthStatus));
        });
        OpenDownloadFolderCommand = new RelayCommand(OpenDownloadFolder);
    }

    public ObservableCollection<LanguageOption> LanguageOptions { get; }
    public SnackbarMessageQueue MessageQueue { get; } = new(TimeSpan.FromSeconds(3));

    public ICommand SaveCommand { get; }
    public ICommand CheckAuthCommand { get; }
    public ICommand OpenDownloadFolderCommand { get; }

    public string DownloadDir
    {
        get => _downloadDir;
        set { if (SetProperty(ref _downloadDir, value)) IsDirty = true; }
    }

    public string DefaultSpeed
    {
        get => _defaultSpeed;
        set { if (SetProperty(ref _defaultSpeed, value)) IsDirty = true; }
    }

    public int DefaultRetryCount
    {
        get => _defaultRetryCount;
        set { if (SetProperty(ref _defaultRetryCount, value)) IsDirty = true; }
    }

    public int DefaultLimit
    {
        get => _defaultLimit;
        set { if (SetProperty(ref _defaultLimit, value)) IsDirty = true; }
    }

    public bool DryRun
    {
        get => _dryRun;
        set { if (SetProperty(ref _dryRun, value)) IsDirty = true; }
    }

    public string SelectedLanguageCode
    {
        get => _selectedLanguageCode;
        set
        {
            var normalized = LanguageCode.Normalize(value);
            if (SetProperty(ref _selectedLanguageCode, normalized))
            {
                IsDirty = true;
            }
        }
    }

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                IsDirty = true;
            }
        }
    }

    public string AuthStatus
    {
        get => _authStatus;
        private set => SetProperty(ref _authStatus, value);
    }

    public bool IsAuthenticated
    {
        get => _isAuthenticated;
        private set => SetProperty(ref _isAuthenticated, value);
    }

    public bool IsDirty
    {
        get => _isDirty;
        private set
        {
            if (SetProperty(ref _isDirty, value) && SaveCommand is RelayCommand cmd)
            {
                cmd.RaiseCanExecuteChanged();
            }
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    public async Task LoadAsync()
    {
        var environment = _environmentResolver.ResolvePythonEnvironment();
        if (environment is null)
        {
            StatusMessage = T("vm.python.not_found");
            return;
        }

        var configJson = await _runPythonCommandAsync(environment.RootDirectory, environment.PythonExecutable, new[] { "--config-get" });
        if (!string.IsNullOrWhiteSpace(configJson))
        {
            try
            {
                using var doc = JsonDocument.Parse(configJson);
                var root = doc.RootElement;
                if (root.TryGetProperty("download_dir", out var dd) && dd.ValueKind == JsonValueKind.String)
                    DownloadDir = DownloadDirectoryResolver.Normalize(dd.GetString());
                if (root.TryGetProperty("speed", out var sp) && sp.ValueKind == JsonValueKind.String)
                    DefaultSpeed = sp.GetString() ?? "normal";
                if (root.TryGetProperty("retry_count", out var rc) && rc.ValueKind == JsonValueKind.Number)
                    DefaultRetryCount = rc.GetInt32();
                if (root.TryGetProperty("default_limit", out var dl) && dl.ValueKind == JsonValueKind.Number)
                    DefaultLimit = dl.GetInt32();
                if (root.TryGetProperty("dry_run", out var dr) && (dr.ValueKind == JsonValueKind.True || dr.ValueKind == JsonValueKind.False))
                    DryRun = dr.GetBoolean();
                if (root.TryGetProperty("ui_language", out var ul) && ul.ValueKind == JsonValueKind.String)
                    SelectedLanguageCode = LanguageCode.Normalize(ul.GetString());
                if (root.TryGetProperty("ui_theme", out var ut) && ut.ValueKind == JsonValueKind.String)
                    IsDarkTheme = string.Equals(ut.GetString(), "dark", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                GuiDiagnostics.LogWarning("Settings.Load", "Failed to parse settings returned from Python.", ex);
                StatusMessage = T("vm.settings.parse_failed");
            }
        }

        _setLanguage(SelectedLanguageCode);
        AuthStatus = T("vm.auth.checking");
        IsDirty = false;
        await CheckAuthAsync();
    }

    private async Task CheckAuthAsync()
    {
        var environment = _environmentResolver.ResolvePythonEnvironment();
        if (environment is null)
        {
            AuthStatus = T("vm.python.not_found");
            IsAuthenticated = false;
            return;
        }

        var result = await _runPythonCommandAsync(environment.RootDirectory, environment.PythonExecutable, new[] { "--auth-status" });
        if (!string.IsNullOrWhiteSpace(result))
        {
            try
            {
                using var doc = JsonDocument.Parse(result);
                var root = doc.RootElement;
                var authed = root.TryGetProperty("authenticated", out var a) && a.GetBoolean();
                IsAuthenticated = authed;
                if (authed)
                {
                    var masked = root.TryGetProperty("token_masked", out var t) ? t.GetString() : "***";
                    AuthStatus = Tf("vm.auth.authenticated", masked ?? "***");
                }
                else
                {
                    AuthStatus = T("vm.auth.not_authenticated");
                }
            }
            catch (Exception ex)
            {
                GuiDiagnostics.LogWarning("Settings.AuthStatus", "Failed to parse authentication status returned from Python.", ex);
                AuthStatus = T("vm.auth.check_failed");
                IsAuthenticated = false;
            }
        }
        else
        {
            AuthStatus = T("vm.auth.check_failed");
            IsAuthenticated = false;
        }
    }

    internal async Task<bool> SaveAsync()
    {
        var environment = _environmentResolver.ResolvePythonEnvironment();
        if (environment is null)
        {
            StatusMessage = T("vm.python.not_found");
            return false;
        }

        var args = new[]
        {
            "--config-set",
            $"download_dir={DownloadDir}",
            $"speed={DefaultSpeed}",
            $"retry_count={DefaultRetryCount}",
            $"default_limit={DefaultLimit}",
            $"dry_run={DryRun.ToString().ToLowerInvariant()}",
            $"ui_language={SelectedLanguageCode}",
            $"ui_theme={(IsDarkTheme ? "dark" : "light")}",
        };

        var result = await _runPythonCommandAsync(environment.RootDirectory, environment.PythonExecutable, args);
        if (result != null)
        {
            _setLanguage(SelectedLanguageCode);
            _applyTheme(IsDarkTheme);
            IsDirty = false;
            StatusMessage = T("vm.settings.saved");
            MessageQueue.Enqueue(T("snackbar.settings_saved"));
            await CheckAuthAsync();
            return true;
        }

        StatusMessage = T("vm.settings.save_failed");
        return false;
    }

    private void OpenDownloadFolder()
    {
        var fullPath = DownloadDirectoryResolver.ResolveFullPath(_environmentResolver.ResolveWorkingRoot(), DownloadDir);
        if (Directory.Exists(fullPath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = fullPath,
                UseShellExecute = true,
            });
        }
        else
        {
            StatusMessage = Tf("vm.folder.not_found", fullPath);
        }
    }

    private static async Task<string?> RunPythonCommandAsync(string workingDir, string pythonExe, string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = pythonExe,
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8,
            StandardErrorEncoding = Encoding.UTF8,
            UseShellExecute = false,
            CreateNoWindow = true,
        };
        psi.ArgumentList.Add("-m");
        psi.ArgumentList.Add("pixiv_getter");
        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        try
        {
            using var process = Process.Start(psi);
            if (process is null)
            {
                GuiDiagnostics.LogError("Settings.PythonCommand", "Process.Start returned null for settings Python command.");
                return null;
            }

            var outputTask = process.StandardOutput.ReadToEndAsync();
            var errorTask = process.StandardError.ReadToEndAsync();
            await process.WaitForExitAsync();
            var output = await outputTask;
            var error = await errorTask;
            if (process.ExitCode != 0)
            {
                GuiDiagnostics.LogWarning(
                    "Settings.PythonCommand",
                    $"Python command exited with code {process.ExitCode}. {GuiDiagnostics.SummarizeProcessError(error)}");
                return null;
            }

            return output.Trim();
        }
        catch (Exception ex)
        {
            GuiDiagnostics.LogError("Settings.PythonCommand", "Failed to execute settings Python command.", ex);
            return null;
        }
    }

    private static string T(string key) => LocalizationService.Instance.Tr(key);

    private static string Tf(string key, params object[] args) => LocalizationService.Instance.Format(key, args);
}
