namespace PixivGetterGui.Tests;

public class UiSmokeWindowLoadTests
{
    [Fact]
    public void MainWindow_CanBeConstructed()
    {
        WpfTestHost.Run(() =>
        {
            var window = new MainWindow();
            Assert.NotNull(window);
            window.Close();
        });
    }

    [Fact]
    public void SettingsWindow_CanBeConstructed()
    {
        WpfTestHost.Run(() =>
        {
            var window = new SettingsWindow();
            Assert.NotNull(window);
            window.Close();
        });
    }

    [Fact]
    public void AboutWindow_CanBeConstructed()
    {
        WpfTestHost.Run(() =>
        {
            var window = new AboutWindow();
            Assert.NotNull(window);
            window.Close();
        });
    }
}
