using System.Reflection;
using System.Windows;
using PixivGetterGui.Localization;

namespace PixivGetterGui;

public partial class AboutWindow : Window
{
    public AboutWindow()
    {
        InitializeComponent();
        VersionText.Text = $"{LocalizationService.Instance.Tr("about.version_prefix")} {ResolveVersionText()}";
    }

    private void OnCloseClick(object sender, RoutedEventArgs e)
    {
        Close();
    }

    internal static string ResolveVersionText()
    {
        var assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();

        var infoVersion = assembly
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        if (!string.IsNullOrWhiteSpace(infoVersion))
        {
            var plusIndex = infoVersion.IndexOf('+');
            return plusIndex >= 0 ? infoVersion[..plusIndex] : infoVersion;
        }

        var assemblyVersion = assembly.GetName().Version;
        if (assemblyVersion is not null)
        {
            return $"{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}";
        }

        return LocalizationService.Instance.Tr("about.version_unknown");
    }
}
