using System.Windows;
using Microsoft.Win32;
using PixivGetterGui.Localization;
using PixivGetterGui.ViewModels;

namespace PixivGetterGui;

public partial class SettingsWindow : Window
{
    public SettingsWindow()
    {
        InitializeComponent();
        var viewModel = new SettingsViewModel();
        DataContext = viewModel;

        Loaded += async (_, _) => await viewModel.LoadAsync();
    }

    internal SettingsWindow(SettingsViewModel viewModel, bool autoLoadSettings = false)
    {
        InitializeComponent();
        DataContext = viewModel;

        if (autoLoadSettings)
        {
            Loaded += async (_, _) => await viewModel.LoadAsync();
        }
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    private void OnBrowseFolderClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFolderDialog
        {
            Title = LocalizationService.Instance.Tr("settings.field.download_folder"),
        };

        if (dialog.ShowDialog(this) == true && DataContext is SettingsViewModel vm)
        {
            vm.DownloadDir = dialog.FolderName;
        }
    }
}
