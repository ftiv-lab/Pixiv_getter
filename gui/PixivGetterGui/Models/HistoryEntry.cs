using System;

namespace PixivGetterGui.Models;

internal sealed class HistoryEntry
{
    public int IllustId { get; init; }
    public DateTime? DownloadedAt { get; init; }
    public string DownloadedAtDisplay => DownloadedAt?.ToLocalTime().ToString("yyyy-MM-dd HH:mm") ?? "";
}
