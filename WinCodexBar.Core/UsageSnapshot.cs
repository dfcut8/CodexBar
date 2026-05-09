namespace WinCodexBar.Core;

public sealed record UsageSnapshot(
    string ProviderId,
    string ProviderName,
    long InputTokens,
    long OutputTokens,
    long CacheTokens,
    decimal? EstimatedCostUsd,
    int FilesScanned,
    int FilesSkipped,
    DateTimeOffset? LatestActivity,
    DateTimeOffset RefreshedAt,
    string? Error,
    IReadOnlyList<UsageLimitSnapshot>? Limits = null)
{
    public long TotalTokens => InputTokens + OutputTokens + CacheTokens;

    public bool HasData => FilesScanned > 0 && Error is null;

    public IReadOnlyList<UsageLimitSnapshot> UsageLimits => Limits ?? [];

    public string Summary
    {
        get
        {
            if (Error is not null)
            {
                return Error;
            }

            if (FilesScanned == 0)
            {
                return "No local CLI usage logs found";
            }

            if (UsageLimits.Count > 0)
            {
                var limits = string.Join(" • ", UsageLimits.Select(limit => $"{limit.Name}: {limit.UsedPercent:0.#}% used, resets {limit.ResetText}"));
                return FilesSkipped > 0 ? $"{limits} ({FilesSkipped} active file skipped)" : limits;
            }

            var cost = EstimatedCostUsd is null ? string.Empty : $" • ${EstimatedCostUsd.Value:0.0000}";
            var warning = FilesSkipped > 0 ? $" • {FilesSkipped} active file skipped" : string.Empty;
            return $"{TotalTokens:N0} tokens{cost}{warning}";
        }
    }
}

public sealed record UsageLimitSnapshot(
    string Name,
    decimal UsedPercent,
    DateTimeOffset? ResetsAt)
{
    public string ResetText => ResetsAt is null ? "unknown" : ResetsAt.Value.ToLocalTime().ToString("g");
}
