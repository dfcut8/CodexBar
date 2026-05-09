using System.Windows;
using WinCodexBar.Core;
using Application = System.Windows.Application;

namespace WinCodexBar.App;

public partial class App : Application
{
    private const string MutexName = "WinCodexBar.SingleInstance";
    private Mutex? mutex;
    private MainWindow? mainWindow;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        mutex = new Mutex(true, MutexName, out var createdNew);
        if (!createdNew)
        {
            Shutdown();
            return;
        }

        var settingsService = new SettingsService();
        var settings = await settingsService.LoadAsync();
        var refreshService = new UsageRefreshService(
        [
            new CodexUsageProvider()
        ]);

        mainWindow = new MainWindow(settingsService, settings, refreshService);
        MainWindow = mainWindow;
        mainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        mainWindow?.Dispose();
        mutex?.Dispose();
        base.OnExit(e);
    }
}
