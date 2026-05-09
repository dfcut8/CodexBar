using WinCodexBar.Core;
using Media = System.Windows.Media;

namespace WinCodexBar.App;

public sealed class UsageSnapshotViewModel
{
    public required string Summary { get; init; }

    public required IReadOnlyList<UsageLimitViewModel> Limits { get; init; }

    public static UsageSnapshotViewModel FromSnapshot(UsageSnapshot snapshot)
    {
        return new UsageSnapshotViewModel
        {
            Summary = BuildSummary(snapshot),
            Limits = snapshot.UsageLimits.Select(UsageLimitViewModel.FromSnapshot).ToArray()
        };
    }

    private static string BuildSummary(UsageSnapshot snapshot)
    {
        if (snapshot.Error is not null)
        {
            return snapshot.Error;
        }

        if (snapshot.FilesScanned == 0)
        {
            return "NO LOCAL CLI USAGE LOGS FOUND";
        }

        var tokenText = snapshot.UsageLimits.Count > 0
            ? "QUOTA FROM LOCAL CODEX CLI LOGS"
            : snapshot.TotalTokens > 0
                ? $"{snapshot.TotalTokens:N0} LOCAL TOKENS"
                : "LOCAL USAGE LOG FOUND";
        var costText = snapshot.EstimatedCostUsd is null ? string.Empty : $" • ${snapshot.EstimatedCostUsd.Value:0.0000}";
        var skipText = snapshot.FilesSkipped > 0 ? $" • SKIPPED {snapshot.FilesSkipped} ACTIVE FILE" : string.Empty;
        return $"{tokenText}{costText}{skipText}";
    }
}

public sealed class UsageLimitViewModel
{
    public required string Name { get; init; }

    public required decimal UsedPercent { get; init; }

    public required string LeftSummary { get; init; }

    public required string ResetSummary { get; init; }

    public required Media.Brush BarBrush { get; init; }

    public static UsageLimitViewModel FromSnapshot(UsageLimitSnapshot snapshot)
    {
        var leftPercent = Math.Max(0, 100 - snapshot.UsedPercent);
        return new UsageLimitViewModel
        {
            Name = snapshot.Name.ToUpperInvariant(),
            UsedPercent = snapshot.UsedPercent,
            LeftSummary = $"{leftPercent:0.#}% LEFT",
            ResetSummary = $"RESETS {snapshot.ResetText.ToUpperInvariant()}",
            BarBrush = CreateBarBrush(leftPercent)
        };
    }

    private static Media.Brush CreateBarBrush(decimal leftPercent)
    {
        var color = leftPercent switch
        {
            > 50 => Media.Color.FromRgb(16, 124, 16),
            > 25 => Media.Color.FromRgb(247, 149, 0),
            _ => Media.Color.FromRgb(196, 43, 28)
        };

        var brush = new Media.SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
