namespace WinCodexBar.Core;

public abstract class LocalJsonlUsageProvider : IUsageProvider
{
    private readonly JsonlUsageScanner scanner = new();

    protected LocalJsonlUsageProvider(string id, string displayName, IReadOnlyList<string> candidatePaths)
    {
        Id = id;
        DisplayName = displayName;
        CandidatePaths = candidatePaths;
    }

    public string Id { get; }

    public string DisplayName { get; }

    public IReadOnlyList<string> CandidatePaths { get; }

    public async Task<UsageSnapshot> RefreshAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await scanner.ScanAsync(CandidatePaths, TimeSpan.FromDays(30), cancellationToken).ConfigureAwait(false);
            return new UsageSnapshot(
                Id,
                DisplayName,
                result.InputTokens,
                result.OutputTokens,
                result.CacheTokens,
                result.EstimatedCostUsd == 0 ? null : result.EstimatedCostUsd,
                result.FilesScanned,
                result.FilesSkipped,
                result.LatestActivity,
                DateTimeOffset.Now,
                null,
                result.Limits);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return new UsageSnapshot(Id, DisplayName, 0, 0, 0, null, 0, 0, null, DateTimeOffset.Now, ex.Message);
        }
    }
}
