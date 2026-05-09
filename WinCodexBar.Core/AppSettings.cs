using System.Text.Json.Serialization;

namespace WinCodexBar.Core;

public sealed class AppSettings
{
    public RefreshFrequency RefreshFrequency { get; set; } = RefreshFrequency.FiveMinutes;

    public bool StayOnTop { get; set; }

    public AppTheme Theme { get; set; } = AppTheme.Light;

    public CodexUsageSource CodexUsageSource { get; set; } = CodexUsageSource.Auto;

    public List<ProviderSettings> Providers { get; set; } =
    [
        new ProviderSettings("codex", true)
    ];

    public bool IsProviderEnabled(string providerId)
    {
        return Providers.FirstOrDefault(provider => provider.Id == providerId)?.Enabled ?? true;
    }

    public void SetProviderEnabled(string providerId, bool enabled)
    {
        var provider = Providers.FirstOrDefault(item => item.Id == providerId);
        if (provider is null)
        {
            Providers.Add(new ProviderSettings(providerId, enabled));
            return;
        }

        provider.Enabled = enabled;
    }

    public void Normalize()
    {
        Providers = Providers
            .Where(provider => provider.Id.Equals("codex", StringComparison.OrdinalIgnoreCase))
            .ToList();

        EnsureProvider("codex");
    }

    private void EnsureProvider(string id)
    {
        if (Providers.All(provider => provider.Id != id))
        {
            Providers.Add(new ProviderSettings(id, true));
        }
    }
}

public sealed class ProviderSettings
{
    public ProviderSettings()
    {
        Id = string.Empty;
    }

    [JsonConstructor]
    public ProviderSettings(string id, bool enabled)
    {
        Id = id;
        Enabled = enabled;
    }

    public string Id { get; set; }

    public bool Enabled { get; set; }
}
