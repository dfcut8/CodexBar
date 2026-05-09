namespace WinCodexBar.Core;

public sealed class UsageRefreshService
{
    private readonly IReadOnlyList<IUsageProvider> providers;

    public UsageRefreshService(IEnumerable<IUsageProvider> providers)
    {
        this.providers = providers.ToArray();
    }

    public IReadOnlyList<IUsageProvider> Providers => providers;

    public async Task<IReadOnlyList<UsageSnapshot>> RefreshAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        var enabledProviders = providers
            .Where(provider => settings.IsProviderEnabled(provider.Id))
            .ToArray();

        var tasks = enabledProviders.Select(provider => provider.RefreshAsync(settings, cancellationToken));
        return await Task.WhenAll(tasks).ConfigureAwait(false);
    }
}
