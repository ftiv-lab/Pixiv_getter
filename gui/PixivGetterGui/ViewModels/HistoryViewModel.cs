using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Input;
using PixivGetterGui.Commands;
using PixivGetterGui.Localization;
using PixivGetterGui.Models;
using PixivGetterGui.Services;

namespace PixivGetterGui.ViewModels;

internal sealed class HistoryViewModel : ObservableObject
{
    private string _filterText = string.Empty;
    private bool _isLoading;
    private string _statusMessage = string.Empty;

    public HistoryViewModel()
    {
        Items = new ObservableCollection<HistoryEntry>();
        ItemsView = CollectionViewSource.GetDefaultView(Items);
        ItemsView.Filter = FilterPredicate;

        OpenInPixivCommand = new RelayCommand<HistoryEntry>(OpenInPixiv);

        _ = LoadHistoryAsync();
    }

    public ObservableCollection<HistoryEntry> Items { get; }
    public ICollectionView ItemsView { get; }
    public ICommand OpenInPixivCommand { get; }

    public string FilterText
    {
        get => _filterText;
        set
        {
            if (SetProperty(ref _filterText, value))
            {
                ItemsView.Refresh();
                OnPropertyChanged(nameof(FilteredCount));
            }
        }
    }

    public int TotalCount => Items.Count;
    public int FilteredCount => ItemsView.Cast<object>().Count();

    public bool IsLoading
    {
        get => _isLoading;
        private set => SetProperty(ref _isLoading, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set => SetProperty(ref _statusMessage, value);
    }

    private bool FilterPredicate(object obj)
    {
        if (string.IsNullOrWhiteSpace(_filterText))
            return true;
        if (obj is not HistoryEntry entry)
            return false;
        return entry.IllustId.ToString().Contains(_filterText, StringComparison.OrdinalIgnoreCase)
               || (entry.DownloadedAtDisplay.Contains(_filterText, StringComparison.OrdinalIgnoreCase));
    }

    private async Task LoadHistoryAsync()
    {
        IsLoading = true;
        StatusMessage = T("history.status.loading");

        try
        {
            var loadedEntries = await Task.Run(ReadHistoryEntries);

            Items.Clear();
            foreach (var entry in loadedEntries)
            {
                Items.Add(entry);
            }

            ItemsView.Refresh();
            OnPropertyChanged(nameof(TotalCount));
            OnPropertyChanged(nameof(FilteredCount));
            StatusMessage = loadedEntries.Count == 0
                ? T("history.status.empty")
                : T("history.status.loaded");
        }
        catch (Exception ex)
        {
            GuiDiagnostics.LogError("History.Load", "Failed to load download history.", ex);
            StatusMessage = Tf("history.status.load_failed", ex.Message);
        }
        finally
        {
            IsLoading = false;
        }
    }

    private static List<HistoryEntry> ReadHistoryEntries()
    {
        var historyPath = ResolveHistoryJsonPath();
        if (historyPath is null || !File.Exists(historyPath))
        {
            return new List<HistoryEntry>();
        }

        var json = File.ReadAllText(historyPath);
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        var items = new List<HistoryEntry>();
        var detailedIds = new HashSet<int>();

        if (root.TryGetProperty("history", out var historyArray)
            && historyArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in historyArray.EnumerateArray())
            {
                if (!item.TryGetProperty("illust_id", out var idProp)
                    || !idProp.TryGetInt32(out var illustId))
                {
                    continue;
                }

                DateTime? downloadedAt = null;
                if (item.TryGetProperty("downloaded_at", out var dtProp)
                    && dtProp.ValueKind == JsonValueKind.String
                    && DateTime.TryParse(
                        dtProp.GetString(),
                        CultureInfo.InvariantCulture,
                        DateTimeStyles.RoundtripKind,
                        out var dt))
                {
                    downloadedAt = dt;
                }

                items.Add(new HistoryEntry
                {
                    IllustId = illustId,
                    DownloadedAt = downloadedAt,
                });
                detailedIds.Add(illustId);
            }
        }

        if (root.TryGetProperty("downloaded_ids", out var idsArray)
            && idsArray.ValueKind == JsonValueKind.Array)
        {
            foreach (var idElem in idsArray.EnumerateArray())
            {
                if (idElem.TryGetInt32(out var id) && !detailedIds.Contains(id))
                {
                    items.Add(new HistoryEntry
                    {
                        IllustId = id,
                        DownloadedAt = null,
                    });
                }
            }
        }

        return items
            .OrderByDescending(x => x.DownloadedAt ?? DateTime.MinValue)
            .ThenByDescending(x => x.IllustId)
            .ToList();
    }

    private static void OpenInPixiv(HistoryEntry? entry)
    {
        if (entry is null)
        {
            return;
        }
        // URL injection prevention: only allow numeric IDs
        var id = entry.IllustId;
        if (id <= 0)
            return;
        Process.Start(new ProcessStartInfo
        {
            FileName = $"https://www.pixiv.net/artworks/{id}",
            UseShellExecute = true,
        });
    }

    private static string? ResolveHistoryJsonPath()
    {
        var cursor = new DirectoryInfo(AppContext.BaseDirectory);
        for (var i = 0; i < 10 && cursor is not null; i++)
        {
            var candidate = Path.Combine(cursor.FullName, "data", "history.json");
            if (File.Exists(candidate))
                return candidate;
            cursor = cursor.Parent;
        }
        return null;
    }

    private static string T(string key) => LocalizationService.Instance.Tr(key);

    private static string Tf(string key, params object[] args) => LocalizationService.Instance.Format(key, args);
}
