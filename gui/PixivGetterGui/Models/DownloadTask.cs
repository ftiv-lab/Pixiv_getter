using System;
using PixivGetterGui.Localization;
using PixivGetterGui.ViewModels;

namespace PixivGetterGui.Models;

public enum TaskStatus
{
    Pending,
    Running,
    Completed,
    Failed,
    Cancelled,
}

public sealed class DownloadTask : ObservableObject
{
    private TaskStatus _status = TaskStatus.Pending;
    private int _processed;
    private int _downloaded;
    private int _skipped;
    private int _failed;
    private double _progressPercent;
    private string _currentTitle = string.Empty;
    private DateTime? _startTime;
    private DateTime? _endTime;

    public DownloadTask(
        string mode,
        int? targetId,
        string? restrict,
        string speed,
        int limit,
        int retryCount,
        bool dryRun)
    {
        Id = Guid.NewGuid();
        Mode = mode;
        TargetId = targetId;
        Restrict = restrict;
        Speed = speed;
        Limit = limit;
        RetryCount = retryCount;
        DryRun = dryRun;
    }

    public Guid Id { get; }
    public string Mode { get; }
    public int? TargetId { get; }
    public string? Restrict { get; }
    public string Speed { get; }
    public int Limit { get; }
    public int RetryCount { get; }
    public bool DryRun { get; }

    public TaskStatus Status
    {
        get => _status;
        set => SetProperty(ref _status, value);
    }

    public int Processed
    {
        get => _processed;
        set => SetProperty(ref _processed, value);
    }

    public int Downloaded
    {
        get => _downloaded;
        set => SetProperty(ref _downloaded, value);
    }

    public int Skipped
    {
        get => _skipped;
        set => SetProperty(ref _skipped, value);
    }

    public int Failed
    {
        get => _failed;
        set => SetProperty(ref _failed, value);
    }

    public double ProgressPercent
    {
        get => _progressPercent;
        set => SetProperty(ref _progressPercent, value);
    }

    public string CurrentTitle
    {
        get => _currentTitle;
        set => SetProperty(ref _currentTitle, value);
    }

    public DateTime? StartTime
    {
        get => _startTime;
        set => SetProperty(ref _startTime, value);
    }

    public DateTime? EndTime
    {
        get => _endTime;
        set => SetProperty(ref _endTime, value);
    }

    public string DisplayName
    {
        get
        {
            var name = Mode;
            if (TargetId is > 0)
            {
                name += $":{TargetId}";
            }
            if (Limit > 0)
            {
                name += LocalizationService.Instance.Format("task.display.limit_suffix", Limit);
            }
            if (DryRun)
            {
                name += LocalizationService.Instance.Tr("task.display.dry_suffix");
            }
            return name;
        }
    }

    public string StatusIcon => Status switch
    {
        TaskStatus.Pending => "\u2500",    // ─
        TaskStatus.Running => "\u25B6",    // ▶
        TaskStatus.Completed => "\u2713",  // ✓
        TaskStatus.Failed => "\u2717",     // ✗
        TaskStatus.Cancelled => "\u25A0",  // ■
        _ => "?",
    };
}
