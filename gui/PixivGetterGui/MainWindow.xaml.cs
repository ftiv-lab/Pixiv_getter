using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using PixivGetterGui.Localization;
using PixivGetterGui.ViewModels;

namespace PixivGetterGui;

public partial class MainWindow : Window
{
    private readonly MainViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();
        _viewModel = new MainViewModel();
        DataContext = _viewModel;

        if (Environment.GetCommandLineArgs().Contains("--autorun-bookmarks-dry-run"))
        {
            Loaded += OnLoadedAutoRunAsync;
        }
    }

    private async void OnLoadedAutoRunAsync(object sender, RoutedEventArgs e)
    {
        var exitCode = await _viewModel.RunBookmarksDryRunAsync(limit: 5);
        Application.Current.Shutdown(exitCode);
    }

    private async void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        var settingsWindow = new SettingsWindow { Owner = this };
        settingsWindow.ShowDialog();
        // Reload config so Main reflects any saved changes
        await _viewModel.LoadSettingsFromConfigAsync();
    }

    private void OnLogTextChanged(object sender, TextChangedEventArgs e)
    {
        if (sender is TextBox textBox)
        {
            textBox.ScrollToEnd();
        }
    }

    private void OnAboutClick(object sender, RoutedEventArgs e)
    {
        var aboutWindow = new AboutWindow { Owner = this };
        aboutWindow.ShowDialog();
    }

    private void OnHistoryClick(object sender, RoutedEventArgs e)
    {
        var historyWindow = new HistoryWindow { Owner = this };
        historyWindow.ShowDialog();
    }

    private void OnOpenDownloadFolderClick(object sender, RoutedEventArgs e)
    {
        var downloadPath = _viewModel.ResolveDownloadFolderPath();
        if (Directory.Exists(downloadPath))
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = downloadPath,
                UseShellExecute = true,
            });
        }
        else
        {
            MessageBox.Show(
                LocalizationService.Instance.Format("dialog.folder_not_found.body", downloadPath),
                LocalizationService.Instance.Tr("dialog.folder_not_found.title"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
    }

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        if (_viewModel.IsSettingsLoading)
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            DropOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        var text = GetDragText(e.Data);
        var isSupportedPixivUrl = MainViewModel.ParsePixivUrl(text ?? string.Empty) is not null;

        e.Effects = isSupportedPixivUrl ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
        DropOverlay.Visibility = isSupportedPixivUrl ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnWindowDrop(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
        e.Handled = true;

        if (_viewModel.IsSettingsLoading)
        {
            return;
        }

        var text = GetDragText(e.Data);
        if (!string.IsNullOrWhiteSpace(text))
        {
            if (_viewModel.TryParsePixivUrl(text))
            {
                _viewModel.MessageQueue.Enqueue(
                    LocalizationService.Instance.Tr("snackbar.url_detected"));
            }
        }
    }

    private void OnWindowDragLeave(object sender, DragEventArgs e)
    {
        DropOverlay.Visibility = Visibility.Collapsed;
    }

    private static string? GetDragText(IDataObject data)
    {
        if (data.GetDataPresent(DataFormats.UnicodeText))
        {
            return data.GetData(DataFormats.UnicodeText) as string;
        }

        if (data.GetDataPresent(DataFormats.Text))
        {
            return data.GetData(DataFormats.Text) as string;
        }

        return null;
    }
}
