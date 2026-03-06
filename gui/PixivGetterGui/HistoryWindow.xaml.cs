using System.Windows;
using PixivGetterGui.ViewModels;

namespace PixivGetterGui;

public partial class HistoryWindow : Window
{
    public HistoryWindow()
    {
        InitializeComponent();
        DataContext = new HistoryViewModel();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }
}
