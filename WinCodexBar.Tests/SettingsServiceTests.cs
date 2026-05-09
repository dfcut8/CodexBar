using WinCodexBar.Core;

namespace WinCodexBar.Tests;

public sealed class SettingsServiceTests
{
    [Fact]
    public async Task LoadAsync_CreatesDefaultsWhenFileIsMissing()
    {
        var settingsPath = Path.Combine(Path.GetTempPath(), "WinCodexBar.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(settingsPath);

        var settings = await service.LoadAsync();

        Assert.True(File.Exists(settingsPath));
        Assert.Equal(RefreshFrequency.FiveMinutes, settings.RefreshFrequency);
        Assert.True(settings.IsProviderEnabled("codex"));
    }

    [Fact]
    public async Task SaveAsync_PersistsRefreshAndStayOnTop()
    {
        var settingsPath = Path.Combine(Path.GetTempPath(), "WinCodexBar.Tests", Guid.NewGuid().ToString("N"), "settings.json");
        var service = new SettingsService(settingsPath);
        var settings = new AppSettings
        {
            RefreshFrequency = RefreshFrequency.OneMinute,
            StayOnTop = true,
            Theme = AppTheme.Dark,
            CodexUsageSource = CodexUsageSource.OAuthApi
        };

        await service.SaveAsync(settings);
        var loaded = await service.LoadAsync();

        Assert.Equal(RefreshFrequency.OneMinute, loaded.RefreshFrequency);
        Assert.True(loaded.StayOnTop);
        Assert.Equal(AppTheme.Dark, loaded.Theme);
        Assert.Equal(CodexUsageSource.OAuthApi, loaded.CodexUsageSource);
    }
}
