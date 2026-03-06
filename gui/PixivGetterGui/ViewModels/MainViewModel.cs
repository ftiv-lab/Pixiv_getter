using System;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using MaterialDesignThemes.Wpf;
using PixivGetterGui.Commands;
using PixivGetterGui.Localization;
using PixivGetterGui.Models;
using PixivGetterGui.Services;

namespace PixivGetterGui.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private const int MaxLogLines = 1000;
    private readonly IEnvironmentResolver _environmentResolver;
    private readonly PythonRunner _runner;
    private readonly Func<Task<string?>> _loadConfigJsonAsync;
    private readonly StringBuilder _logBuilder = new();
    private readonly StreamWriter? _logFileWriter;
    private readonly SemaphoreSlim _settingsLoadLock = new(1, 1);
    private int _logLineCount;
    private CancellationTokenSource? _cts;
    private Task _settingsLoadTask = Task.CompletedTask;
    private int _activeLimit;
    private bool _isQueueRunning;
    private bool _uiLogWriteFailureReported;

    private string _selectedMode = "bookmarks";
    private string _selectedSpeed = "normal";
    private string _selectedRestrict = "(default)";
    private bool _isDryRun = true;
    private int _limit = 5;
    private int _retryCount = 3;
    private string _targetIdText = string.Empty;
    private string _downloadDir = "downloads";
    private bool _isRunning;
    private double _progressPercent;
    private int _processed;
    private int _downloaded;
    private int _skipped;
    private int _failed;
    private string _currentTitle = "-";
    private string _statusText = string.Empty;
    private string _logsText = string.Empty;
    private DownloadTask? _selectedTask;
    private bool _isSettingsLoading;

    public MainViewModel()
        : this(new PythonRunner(), InitLogWriter())
    {
    }

    private static StreamWriter? InitLogWriter()
    {
        try
        {
            var logDir = GuiDiagnostics.ResolveLogDirectory();
            var logFile = Path.Combine(logDir, $"gui_{DateTime.Now:yyyyMMdd_HHmmss}.log");
            return new StreamWriter(logFile, append: true, System.Text.Encoding.UTF8) { AutoFlush = true };
        }
        catch (Exception ex)
        {
            GuiDiagnostics.LogWarning("Main.UiLog", "Failed to initialize GUI session log writer.", ex);
            return null;
        }
    }

    internal MainViewModel(
        PythonRunner runner,
        StreamWriter? logWriter = null,
        Func<Task<string?>>? loadConfigJsonAsync = null,
        bool autoLoadSettings = true,
        IEnvironmentResolver? environmentResolver = null)
    {
        _environmentResolver = environmentResolver ?? new EnvironmentResolver();
        _runner = runner;
        _logFileWriter = logWriter;
        _loadConfigJsonAsync = loadConfigJsonAsync ?? LoadConfigJsonFromPythonAsync;
        ModeOptions = new ObservableCollection<string> { "bookmarks", "following", "user", "illust" };
        SpeedOptions = new ObservableCollection<string> { "fast", "normal", "slow" };
        RestrictOptions = new ObservableCollection<string> { "(default)", "public", "private" };
        Tasks = new ObservableCollection<DownloadTask>();
        Tasks.CollectionChanged += OnTasksCollectionChanged;

        AddTaskCommand = new RelayCommand(AddTask, () => !IsSettingsLoading && !_isQueueRunning && !IsRunning);
        StartQueueCommand = new RelayCommand(async () => await RunQueueAsync(), () => !IsSettingsLoading && !IsRunning && !_isQueueRunning && Tasks.Count > 0);
        StopCommand = new RelayCommand(StopDownload, () => IsRunning);
        StopAllCommand = new RelayCommand(StopAll, () => _isQueueRunning);
        RemoveTaskCommand = new RelayCommand(
            RemoveSelectedTask,
            () => !IsSettingsLoading && !_isQueueRunning && !IsRunning && SelectedTask is not null && SelectedTask.Status is not Models.TaskStatus.Running
        );
        RerunTaskCommand = new RelayCommand(
            RerunSelectedTask,
            () => !IsSettingsLoading && !_isQueueRunning && !IsRunning && SelectedTask is { Status: Models.TaskStatus.Failed or Models.TaskStatus.Cancelled }
        );

        // Keep legacy StartCommand for --autorun compatibility
        StartCommand = new RelayCommand(StartFromUi, () => !IsSettingsLoading && !IsRunning && !_isQueueRunning);
        OpenHelpCommand = new RelayCommand(OpenHelp);

        StatusText = T("vm.ready");

        if (autoLoadSettings)
        {
            _settingsLoadTask = LoadSettingsFromConfigAsync(showLoadingStatus: true);
        }
    }

    public bool IsSettingsLoading
    {
        get => _isSettingsLoading;
        private set
        {
            if (SetProperty(ref _isSettingsLoading, value))
            {
                OnPropertyChanged(nameof(IsSettingsReady));
                RaiseCommandStates();
            }
        }
    }

    public bool IsSettingsReady => !IsSettingsLoading;

    public Task LoadSettingsFromConfigAsync() => LoadSettingsFromConfigAsync(showLoadingStatus: false);

    internal Task WaitForSettingsLoadAsync() => _settingsLoadTask;

    private async Task LoadSettingsFromConfigAsync(bool showLoadingStatus)
    {
        var loadTask = LoadSettingsFromConfigCoreAsync(showLoadingStatus);
        _settingsLoadTask = loadTask;
        await loadTask;
    }

    private async Task LoadSettingsFromConfigCoreAsync(bool showLoadingStatus)
    {
        await _settingsLoadLock.WaitAsync();
        var loadingStatus = T("vm.settings.loading");
        IsSettingsLoading = true;
        if (showLoadingStatus)
        {
            StatusText = loadingStatus;
        }

        try
        {
            var configJson = await _loadConfigJsonAsync();
            if (string.IsNullOrWhiteSpace(configJson))
            {
                return;
            }

            using var doc = JsonDocument.Parse(configJson);
            var root = doc.RootElement;
            if (root.TryGetProperty("speed", out var sp) && sp.ValueKind == JsonValueKind.String)
                SelectedSpeed = sp.GetString() ?? "normal";
            if (root.TryGetProperty("retry_count", out var rc) && rc.ValueKind == JsonValueKind.Number)
                RetryCount = rc.GetInt32();
            if (root.TryGetProperty("default_limit", out var dl) && dl.ValueKind == JsonValueKind.Number)
                Limit = dl.GetInt32();
            if (root.TryGetProperty("dry_run", out var dr) && (dr.ValueKind == JsonValueKind.True || dr.ValueKind == JsonValueKind.False))
                IsDryRun = dr.GetBoolean();
            if (root.TryGetProperty("download_dir", out var dd) && dd.ValueKind == JsonValueKind.String)
                DownloadDir = DownloadDirectoryResolver.Normalize(dd.GetString());
            if (root.TryGetProperty("ui_language", out var ul) && ul.ValueKind == JsonValueKind.String)
                LocalizationService.Instance.SetLanguage(ul.GetString());
            if (root.TryGetProperty("ui_theme", out var ut) && ut.ValueKind == JsonValueKind.String)
                Services.ThemeService.ApplyTheme(string.Equals(ut.GetString(), "dark", StringComparison.OrdinalIgnoreCase));
            AppendLog(T("vm.settings.loaded"));
        }
        catch (Exception ex)
        {
            GuiDiagnostics.LogWarning("Main.SettingsLoad", "Failed to parse GUI settings from config.", ex);
            AppendLog(T("vm.settings.parse_failed_log"));
        }
        finally
        {
            if (showLoadingStatus && string.Equals(StatusText, loadingStatus, StringComparison.Ordinal))
            {
                StatusText = T("vm.ready");
            }

            IsSettingsLoading = false;
            _settingsLoadLock.Release();
        }
    }

    private async Task<string?> LoadConfigJsonFromPythonAsync()
    {
        var environment = _environmentResolver.ResolvePythonEnvironment();
        if (environment is null)
        {
            ReportMissingPythonRuntime("Main.SettingsLoadPython", updateStatusText: true);
            return null;
        }

        AppendLog(Tf("vm.environment_ok", environment.PythonExecutable));
        return await RunPythonCommandAsync(environment.RootDirectory, environment.PythonExecutable, "--config-get");
    }

    private static async Task<string?> RunPythonCommandAsync(string workingDir, string pythonExe, params string[] args)
    {
        var psi = new ProcessStartInfo
        {
            FileName = pythonExe,
            WorkingDirectory = workingDir,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = System.Text.Encoding.UTF8,
            StandardErrorEncoding = System.Text.Encoding.UTF8,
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
                GuiDiagnostics.LogError("Main.PythonCommand", "Process.Start returned null for GUI Python command.");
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
                    "Main.PythonCommand",
                    $"Python command exited with code {process.ExitCode}. {GuiDiagnostics.SummarizeProcessError(error)}");
                return null;
            }

            return output.Trim();
        }
        catch (Exception ex)
        {
            GuiDiagnostics.LogError("Main.PythonCommand", "Failed to execute GUI Python command.", ex);
            return null;
        }
    }

    public ObservableCollection<string> ModeOptions { get; }
    public ObservableCollection<string> SpeedOptions { get; }
    public ObservableCollection<string> RestrictOptions { get; }
    public ObservableCollection<DownloadTask> Tasks { get; }

    public SnackbarMessageQueue MessageQueue { get; } = new(TimeSpan.FromSeconds(3));

    public ICommand StartCommand { get; }
    public ICommand AddTaskCommand { get; }
    public ICommand StartQueueCommand { get; }
    public ICommand StopCommand { get; }
    public ICommand StopAllCommand { get; }
    public ICommand RemoveTaskCommand { get; }
    public ICommand RerunTaskCommand { get; }
    public ICommand OpenHelpCommand { get; }

    public DownloadTask? SelectedTask
    {
        get => _selectedTask;
        set
        {
            if (SetProperty(ref _selectedTask, value))
            {
                RaiseTaskCommands();
            }
        }
    }

    public string SelectedMode
    {
        get => _selectedMode;
        set
        {
            if (SetProperty(ref _selectedMode, value))
            {
                OnPropertyChanged(nameof(NeedsTargetId));
            }
        }
    }

    public string SelectedSpeed
    {
        get => _selectedSpeed;
        set => SetProperty(ref _selectedSpeed, value);
    }

    public string SelectedRestrict
    {
        get => _selectedRestrict;
        set => SetProperty(ref _selectedRestrict, value);
    }

    public string TargetIdText
    {
        get => _targetIdText;
        set => SetProperty(ref _targetIdText, value);
    }

    public string DownloadDir
    {
        get => _downloadDir;
        private set => SetProperty(ref _downloadDir, value);
    }

    public bool NeedsTargetId => SelectedMode is "user" or "illust";

    public bool IsDryRun
    {
        get => _isDryRun;
        set => SetProperty(ref _isDryRun, value);
    }

    public int Limit
    {
        get => _limit;
        set => SetProperty(ref _limit, value);
    }

    public int RetryCount
    {
        get => _retryCount;
        set => SetProperty(ref _retryCount, value);
    }

    public bool IsRunning
    {
        get => _isRunning;
        private set
        {
            if (SetProperty(ref _isRunning, value))
            {
                RaiseCommandStates();
            }
        }
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        private set => SetProperty(ref _progressPercent, value);
    }

    public int Processed
    {
        get => _processed;
        private set => SetProperty(ref _processed, value);
    }

    public int Downloaded
    {
        get => _downloaded;
        private set => SetProperty(ref _downloaded, value);
    }

    public int Skipped
    {
        get => _skipped;
        private set => SetProperty(ref _skipped, value);
    }

    public int Failed
    {
        get => _failed;
        private set => SetProperty(ref _failed, value);
    }

    public string CurrentTitle
    {
        get => _currentTitle;
        private set => SetProperty(ref _currentTitle, value);
    }

    public string StatusText
    {
        get => _statusText;
        private set => SetProperty(ref _statusText, value);
    }

    public string LogsText
    {
        get => _logsText;
        private set => SetProperty(ref _logsText, value);
    }

    // --- Task Queue Management ---

    private void AddTask()
    {
        if (IsSettingsLoading)
        {
            StatusText = T("vm.settings.loading");
            return;
        }

        if (_isQueueRunning || IsRunning)
        {
            AppendLog(T("vm.queue.running_cannot_add"));
            return;
        }

        var mode = string.IsNullOrWhiteSpace(SelectedMode) ? "bookmarks" : SelectedMode;

        int? targetId = null;
        if (NeedsTargetId)
        {
            var parsed = ParseIdFromInput(TargetIdText);
            if (parsed is null)
            {
                StatusText = T("vm.id_required_mode");
                AppendLog(Tf("vm.error.id_required_mode", mode));
                return;
            }
            targetId = parsed;
        }

        string? restrict = null;
        if (SelectedRestrict is "public" or "private")
        {
            restrict = SelectedRestrict;
        }

        var task = new DownloadTask(
            mode: mode,
            targetId: targetId,
            restrict: restrict,
            speed: string.IsNullOrWhiteSpace(SelectedSpeed) ? "normal" : SelectedSpeed,
            limit: Limit < 0 ? 0 : Limit,
            retryCount: RetryCount <= 0 ? 3 : RetryCount,
            dryRun: IsDryRun
        );

        Tasks.Add(task);
        AppendLog(Tf("vm.task.added", task.DisplayName));
        StatusText = Tf("vm.task.added_count", Tasks.Count);
        RaiseCommandStates();
    }

    private async Task RunQueueAsync()
    {
        await WaitForSettingsLoadAsync();

        if (IsRunning || _isQueueRunning)
        {
            return;
        }

        _isQueueRunning = true;
        RaiseCommandStates();

        for (var index = 0; index < Tasks.Count; index++)
        {
            var task = Tasks[index];
            if (task.Status is not Models.TaskStatus.Pending)
            {
                continue;
            }

            if (!_isQueueRunning)
            {
                break;
            }

            await RunTaskAsync(task);
        }

        _isQueueRunning = false;
        if (!IsRunning)
        {
            StatusText = T("vm.queue.finished");
        }
        RaiseCommandStates();
    }

    private async Task RunTaskAsync(DownloadTask task)
    {
        var request = BuildRequestFromTask(task);
        if (request is null)
        {
            task.Status = Models.TaskStatus.Failed;
            return;
        }

        ResetRunState();
        IsRunning = true;
        task.Status = Models.TaskStatus.Running;
        task.StartTime = DateTime.Now;
        StatusText = Tf("vm.task.running", task.DisplayName);
        AppendLog(Tf("vm.task.starting", task.DisplayName));

        _cts = new CancellationTokenSource();
        try
        {
            var exitCode = await _runner.RunAsync(request, evt => HandleTaskEvent(evt, task), _cts.Token);
            if (exitCode == 0)
            {
                task.Status = Models.TaskStatus.Completed;
                StatusText = Tf("vm.task.completed", task.DisplayName);
                MessageQueue.Enqueue(Tf("snackbar.task_completed", task.DisplayName, task.Downloaded, task.Skipped));
            }
            else
            {
                task.Status = Models.TaskStatus.Failed;
                StatusText = Tf("vm.task.failed_exit", exitCode, task.DisplayName);
                MessageQueue.Enqueue(Tf("snackbar.task_failed", task.DisplayName, exitCode));
            }
        }
        catch (OperationCanceledException)
        {
            task.Status = Models.TaskStatus.Cancelled;
            StatusText = Tf("vm.task.cancelled", task.DisplayName);
        }
        catch (Exception ex)
        {
            task.Status = Models.TaskStatus.Failed;
            StatusText = T("vm.runner.error");
            AppendLog(Tf("vm.runner.exception", ex.Message));
            GuiDiagnostics.LogError("Main.RunTask", "Unexpected exception while running queued task.", ex);
        }
        finally
        {
            task.EndTime = DateTime.Now;
            task.ProgressPercent = task.Status == Models.TaskStatus.Completed ? 100 : task.ProgressPercent;
            IsRunning = false;
            _cts?.Dispose();
            _cts = null;
            RaiseTaskCommands();
        }
    }

    private void HandleTaskEvent(PythonEvent runnerEvent, DownloadTask task)
    {
        Application.Current.Dispatcher.Invoke(() =>
        {
            ApplyRunnerEvent(runnerEvent);
            // Mirror progress to task model
            switch (runnerEvent.Type)
            {
                case "progress":
                    task.Processed = runnerEvent.Processed ?? task.Processed;
                    task.Downloaded = runnerEvent.Downloaded ?? task.Downloaded;
                    task.Skipped = runnerEvent.Skipped ?? task.Skipped;
                    task.Failed = runnerEvent.Failed ?? task.Failed;
                    task.CurrentTitle = string.IsNullOrWhiteSpace(runnerEvent.Title) ? task.CurrentTitle : runnerEvent.Title;
                    if (task.Limit > 0 && task.Processed > 0)
                    {
                        task.ProgressPercent = Math.Clamp(task.Processed * 100.0 / task.Limit, 0, 100);
                    }
                    // Notify StatusIcon change
                    task.OnPropertyChanged(nameof(task.StatusIcon));
                    break;
                case "done":
                    task.Processed = runnerEvent.Total ?? task.Processed;
                    task.Downloaded = runnerEvent.Downloaded ?? task.Downloaded;
                    task.Skipped = runnerEvent.Skipped ?? task.Skipped;
                    task.Failed = runnerEvent.Failed ?? task.Failed;
                    break;
            }
        });
    }

    private PythonRunRequest? BuildRequestFromTask(DownloadTask task)
    {
        var environment = _environmentResolver.ResolvePythonEnvironment();
        if (environment is null)
        {
            ReportMissingPythonRuntime("Main.BuildRequestFromTask");
            return null;
        }

        return new PythonRunRequest(
            WorkingDirectory: environment.RootDirectory,
            PythonExecutable: environment.PythonExecutable,
            Mode: task.Mode,
            DryRun: task.DryRun,
            Limit: task.Limit,
            Speed: task.Speed,
            RetryCount: task.RetryCount,
            TargetId: task.TargetId,
            Restrict: task.Restrict
        );
    }

    private void RemoveSelectedTask()
    {
        if (_isQueueRunning || IsRunning)
        {
            return;
        }
        if (SelectedTask is not null && SelectedTask.Status is not Models.TaskStatus.Running)
        {
            Tasks.Remove(SelectedTask);
            SelectedTask = null;
            RaiseCommandStates();
        }
    }

    private void RerunSelectedTask()
    {
        if (_isQueueRunning || IsRunning)
        {
            return;
        }
        if (SelectedTask is null)
        {
            return;
        }

        var old = SelectedTask;
        var newTask = new DownloadTask(
            mode: old.Mode,
            targetId: old.TargetId,
            restrict: old.Restrict,
            speed: old.Speed,
            limit: old.Limit,
            retryCount: old.RetryCount,
            dryRun: old.DryRun
        );

        var index = Tasks.IndexOf(old);
        Tasks.Remove(old);
        Tasks.Insert(index >= 0 ? index : Tasks.Count, newTask);
        SelectedTask = newTask;
        AppendLog(Tf("vm.task.rerun", newTask.DisplayName));
        RaiseCommandStates();
    }

    private void StopAll()
    {
        _isQueueRunning = false;
        StopDownload();
        // Cancel remaining pending tasks
        foreach (var task in Tasks)
        {
            if (task.Status == Models.TaskStatus.Pending)
            {
                task.Status = Models.TaskStatus.Cancelled;
            }
        }
        StatusText = T("vm.all_stopped");
        RaiseCommandStates();
    }

    // --- Legacy single-run support (for --autorun) ---

    public async Task<int> RunBookmarksDryRunAsync(int limit = 5)
    {
        await WaitForSettingsLoadAsync();
        SelectedMode = "bookmarks";
        IsDryRun = true;
        Limit = limit > 0 ? limit : 5;
        return await RunCurrentAsync();
    }

    private async void StartFromUi()
    {
        await WaitForSettingsLoadAsync();

        // If queue has pending tasks, run the queue instead of direct execution
        if (HasPendingTasks())
        {
            await RunQueueAsync();
            return;
        }

        // Otherwise, add current settings as a task and run
        AddTask();
        if (Tasks.Count > 0)
        {
            await RunQueueAsync();
        }
    }

    private bool HasPendingTasks()
    {
        foreach (var t in Tasks)
        {
            if (t.Status == Models.TaskStatus.Pending)
                return true;
        }
        return false;
    }

    private async Task<int> RunCurrentAsync()
    {
        await WaitForSettingsLoadAsync();

        if (IsRunning)
        {
            return -2;
        }

        var request = BuildRequest();
        if (request is null)
        {
            return 2;
        }

        ResetRunState();
        IsRunning = true;
        StatusText = T("vm.starting");
        AppendLog(Tf("vm.starting_run_detail", request.Mode, request.DryRun, request.Limit));

        _cts = new CancellationTokenSource();
        try
        {
            var exitCode = await _runner.RunAsync(request, HandleRunnerEvent, _cts.Token);
            StatusText = exitCode == 0 ? T("vm.completed") : Tf("vm.exited_with_code", exitCode);
            return exitCode;
        }
        catch (OperationCanceledException)
        {
            StatusText = T("vm.stopped");
            return 130;
        }
        catch (Exception ex)
        {
            StatusText = T("vm.runner.error");
            AppendLog(Tf("vm.runner.exception", ex.Message));
            GuiDiagnostics.LogError("Main.RunCurrent", "Unexpected exception while running the active task.", ex);
            return 1;
        }
        finally
        {
            IsRunning = false;
            _cts?.Dispose();
            _cts = null;
        }
    }

    private void StopDownload()
    {
        if (!IsRunning)
        {
            return;
        }

        StatusText = T("vm.stopping");
        AppendLog(T("vm.stop_requested"));
        _cts?.Cancel();
        _runner.Stop();
    }

    private PythonRunRequest? BuildRequest()
    {
        var environment = _environmentResolver.ResolvePythonEnvironment();
        if (environment is null)
        {
            ReportMissingPythonRuntime("Main.BuildRequest", updateStatusText: true);
            return null;
        }

        var safeLimit = Limit < 0 ? 0 : Limit;
        var safeRetry = RetryCount <= 0 ? 3 : RetryCount;
        var mode = string.IsNullOrWhiteSpace(SelectedMode) ? "bookmarks" : SelectedMode;
        var speed = string.IsNullOrWhiteSpace(SelectedSpeed) ? "normal" : SelectedSpeed;

        int? targetId = null;
        if (NeedsTargetId)
        {
            var idText = ParseIdFromInput(TargetIdText);
            if (idText is null)
            {
                StatusText = T("vm.id_required_mode");
                AppendLog(Tf("vm.error.id_required_mode", mode));
                return null;
            }
            targetId = idText;
        }

        string? restrict = null;
        if (SelectedRestrict is "public" or "private")
        {
            restrict = SelectedRestrict;
        }

        return new PythonRunRequest(
            WorkingDirectory: environment.RootDirectory,
            PythonExecutable: environment.PythonExecutable,
            Mode: mode,
            DryRun: IsDryRun,
            Limit: safeLimit,
            Speed: speed,
            RetryCount: safeRetry,
            TargetId: targetId,
            Restrict: restrict
        );
    }

    public string ResolveDownloadFolderPath()
    {
        var workingRoot = _environmentResolver.ResolveWorkingRoot();
        return DownloadDirectoryResolver.ResolveFullPath(workingRoot, DownloadDir);
    }

    private void HandleRunnerEvent(PythonEvent runnerEvent)
    {
        Application.Current.Dispatcher.Invoke(() => ApplyRunnerEvent(runnerEvent));
    }

    private void ApplyRunnerEvent(PythonEvent runnerEvent)
    {
        switch (runnerEvent.Type)
        {
            case "start":
                _activeLimit = runnerEvent.Limit ?? Math.Max(0, Limit);
                StatusText = Tf("vm.running_mode", runnerEvent.Mode ?? SelectedMode);
                AppendLog(Tf("vm.started_run_mode", runnerEvent.Mode ?? SelectedMode));
                break;

            case "progress":
                Processed = runnerEvent.Processed ?? Processed;
                Downloaded = runnerEvent.Downloaded ?? Downloaded;
                Skipped = runnerEvent.Skipped ?? Skipped;
                Failed = runnerEvent.Failed ?? Failed;
                CurrentTitle = string.IsNullOrWhiteSpace(runnerEvent.Title) ? CurrentTitle : runnerEvent.Title;
                UpdateProgressPercent();
                break;

            case "error":
                var category = string.IsNullOrWhiteSpace(runnerEvent.Category) ? T("vm.unknown") : runnerEvent.Category;
                var message = string.IsNullOrWhiteSpace(runnerEvent.Message) ? T("vm.no_message") : runnerEvent.Message;
                AppendLog(Tf("vm.error.category_message", category, message));
                break;

            case "done":
                Processed = runnerEvent.Total ?? Processed;
                Downloaded = runnerEvent.Downloaded ?? Downloaded;
                Skipped = runnerEvent.Skipped ?? Skipped;
                Failed = runnerEvent.Failed ?? Failed;
                ProgressPercent = 100;
                AppendLog(Tf("vm.done_summary", Processed, Downloaded, Skipped, Failed));
                break;

            default:
                if (!string.IsNullOrWhiteSpace(runnerEvent.Message))
                {
                    AppendLog(runnerEvent.Message!);
                }
                break;
        }
    }

    private void ResetRunState()
    {
        _activeLimit = 0;
        Processed = 0;
        Downloaded = 0;
        Skipped = 0;
        Failed = 0;
        CurrentTitle = "-";
        ProgressPercent = 0;
    }

    private void UpdateProgressPercent()
    {
        if (_activeLimit > 0)
        {
            ProgressPercent = Math.Clamp(Processed * 100.0 / _activeLimit, 0, 100);
            return;
        }

        ProgressPercent = 0;
    }

    private void AppendLog(string message)
    {
        if (string.IsNullOrWhiteSpace(message))
        {
            return;
        }

        // Trim old lines when buffer exceeds limit
        if (_logLineCount >= MaxLogLines)
        {
            var text = _logBuilder.ToString();
            var firstNewline = text.IndexOf('\n');
            if (firstNewline >= 0)
            {
                _logBuilder.Remove(0, firstNewline + 1);
                _logLineCount--;
            }
        }

        var timestamp = DateTime.Now.ToString("HH:mm:ss");
        var line = $"[{timestamp}] {message}";

        _logBuilder.AppendLine(line);
        _logLineCount++;
        LogsText = _logBuilder.ToString();

        // Write to log file
        try
        {
            _logFileWriter?.WriteLine($"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}");
        }
        catch (Exception ex)
        {
            if (_uiLogWriteFailureReported)
            {
                return;
            }

            _uiLogWriteFailureReported = true;
            GuiDiagnostics.LogWarning("Main.UiLog", "Failed to write GUI session log.", ex);
        }
    }

    private void ReportMissingPythonRuntime(string area, bool updateStatusText = false)
    {
        GuiDiagnostics.LogWarning(
            area,
            "Python runtime not found. Check bundled python, configured python_executable, or the repo .venv.");
        AppendLog(T("vm.python.venv_missing_log"));
        if (updateStatusText)
        {
            StatusText = T("vm.python.not_found");
        }
    }

    private static int? ParseIdFromInput(string input)
    {
        if (string.IsNullOrWhiteSpace(input))
        {
            return null;
        }

        var trimmed = input.Trim();

        // Direct numeric ID
        if (int.TryParse(trimmed, out var directId) && directId > 0)
        {
            return directId;
        }

        // Pixiv URL patterns:
        //   https://www.pixiv.net/users/12345
        //   https://www.pixiv.net/artworks/98765
        //   https://www.pixiv.net/en/artworks/98765
        //   https://www.pixiv.net/en/users/12345
        var match = System.Text.RegularExpressions.Regex.Match(
            trimmed,
            @"pixiv\.net/(?:en/)?(?:users|artworks|member_illust\.php\?.*illust_id=)(\d+)",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase
        );
        if (match.Success && int.TryParse(match.Groups[1].Value, out var urlId) && urlId > 0)
        {
            return urlId;
        }

        return null;
    }

    public bool TryParsePixivUrl(string text)
    {
        var result = ParsePixivUrl(text);
        if (result is null) return false;

        SelectedMode = result.Value.Mode;
        TargetIdText = result.Value.Id;
        return true;
    }

    internal static (string Mode, string Id)? ParsePixivUrl(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        if (!string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase)
            && !string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!IsAllowedPixivHost(uri.Host))
        {
            return null;
        }

        var segments = uri.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0)
        {
            return null;
        }

        var index = 0;
        if (string.Equals(segments[0], "en", StringComparison.OrdinalIgnoreCase))
        {
            index = 1;
        }

        if (segments.Length <= index)
        {
            return null;
        }

        if (string.Equals(segments[index], "artworks", StringComparison.OrdinalIgnoreCase))
        {
            if (segments.Length > index + 1 && IsAllDigits(segments[index + 1]))
            {
                return ("illust", segments[index + 1]);
            }

            return null;
        }

        if (string.Equals(segments[index], "users", StringComparison.OrdinalIgnoreCase))
        {
            if (segments.Length <= index + 1 || !IsAllDigits(segments[index + 1]))
            {
                return null;
            }

            var userId = segments[index + 1];
            if (segments.Length > index + 2
                && string.Equals(segments[index + 2], "bookmarks", StringComparison.OrdinalIgnoreCase))
            {
                return ("bookmarks", userId);
            }

            return ("user", userId);
        }

        return null;
    }

    private static bool IsAllowedPixivHost(string host)
    {
        return string.Equals(host, "pixiv.net", StringComparison.OrdinalIgnoreCase)
               || string.Equals(host, "www.pixiv.net", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsAllDigits(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        foreach (var c in value)
        {
            if (!char.IsDigit(c))
            {
                return false;
            }
        }

        return true;
    }

    private void RaiseCommandStates()
    {
        if (AddTaskCommand is RelayCommand add)
        {
            add.RaiseCanExecuteChanged();
        }
        if (StartCommand is RelayCommand start)
        {
            start.RaiseCanExecuteChanged();
        }
        if (StopCommand is RelayCommand stop)
        {
            stop.RaiseCanExecuteChanged();
        }
        if (StartQueueCommand is RelayCommand sq)
        {
            sq.RaiseCanExecuteChanged();
        }
        if (StopAllCommand is RelayCommand sa)
        {
            sa.RaiseCanExecuteChanged();
        }
        RaiseTaskCommands();
    }

    private void RaiseTaskCommands()
    {
        if (RemoveTaskCommand is RelayCommand rm)
        {
            rm.RaiseCanExecuteChanged();
        }
        if (RerunTaskCommand is RelayCommand rr)
        {
            rr.RaiseCanExecuteChanged();
        }
    }

    private void OnTasksCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        RaiseCommandStates();
    }

    private static void OpenHelp()
    {
        var lang = LocalizationService.Instance.CurrentLanguage;
        var helpPath = Path.Combine(AppContext.BaseDirectory, "Resources", "help", lang, "index.html");
        if (!File.Exists(helpPath))
            helpPath = Path.Combine(AppContext.BaseDirectory, "Resources", "help", "ja", "index.html");
        if (File.Exists(helpPath))
            Process.Start(new ProcessStartInfo { FileName = helpPath, UseShellExecute = true });
    }

    private static string T(string key) => LocalizationService.Instance.Tr(key);

    private static string Tf(string key, params object[] args) => LocalizationService.Instance.Format(key, args);
}
