namespace WinCodexBar.Core;

public interface IUsageProvider
{
    string Id { get; }

    string DisplayName { get; }

    IReadOnlyList<string> CandidatePaths { get; }

    Task<UsageSnapshot> RefreshAsync(CancellationToken cancellationToken = default);
}
