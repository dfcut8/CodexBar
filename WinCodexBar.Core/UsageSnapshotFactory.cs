namespace WinCodexBar.Core;

internal static class UsageSnapshotFactory
{
    public static UsageSnapshot Success(
        long inputTokens,
        long outputTokens,
        long cacheTokens,
        decimal? estimatedCostUsd,
        int filesScanned,
        int filesSkipped,
        DateTimeOffset? latestActivity,
        IReadOnlyList<UsageLimitSnapshot>? limits)
    {
        return new UsageSnapshot(
            "codex",
            "Codex",
            inputTokens,
            outputTokens,
            cacheTokens,
            estimatedCostUsd,
            filesScanned,
            filesSkipped,
            latestActivity,
            DateTimeOffset.Now,
            null,
            limits);
    }

    public static UsageSnapshot Error(string message)
    {
        return new UsageSnapshot("codex", "Codex", 0, 0, 0, null, 0, 0, null, DateTimeOffset.Now, message);
    }
}
