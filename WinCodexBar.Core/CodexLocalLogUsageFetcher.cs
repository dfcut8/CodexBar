namespace WinCodexBar.Core;

public sealed class CodexLocalLogUsageFetcher
{
    private readonly JsonlUsageScanner scanner = new();

    public CodexLocalLogUsageFetcher(IReadOnlyList<string> candidatePaths)
    {
        CandidatePaths = candidatePaths;
    }

    public IReadOnlyList<string> CandidatePaths { get; }

    public async Task<UsageSnapshot> FetchAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            var result = await scanner.ScanAsync(CandidatePaths, TimeSpan.FromDays(30), cancellationToken).ConfigureAwait(false);
            return UsageSnapshotFactory.Success(
                result.InputTokens,
                result.OutputTokens,
                result.CacheTokens,
                result.EstimatedCostUsd == 0 ? null : result.EstimatedCostUsd,
                result.FilesScanned,
                result.FilesSkipped,
                result.LatestActivity,
                result.Limits);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return UsageSnapshotFactory.Error(ex.Message);
        }
    }
}
