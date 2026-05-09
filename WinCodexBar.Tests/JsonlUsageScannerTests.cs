using WinCodexBar.Core;

namespace WinCodexBar.Tests;

public sealed class JsonlUsageScannerTests
{
    [Fact]
    public async Task ScanAsync_SumsTokensAndCostFromNestedJsonl()
    {
        var directory = CreateTempDirectory();
        var file = Path.Combine(directory, "session.jsonl");
        await File.WriteAllLinesAsync(file,
        [
            """{"timestamp":"2026-05-07T12:00:00Z","message":{"usage":{"input_tokens":100,"output_tokens":40,"cache_read_input_tokens":10,"cost_usd":0.012}}}""",
            """{"created_at":"2026-05-08T12:00:00Z","usage":{"prompt_tokens":"20","completion_tokens":"8","estimated_cost_usd":"0.003"}}"""
        ]);

        var result = await new JsonlUsageScanner().ScanAsync([directory], TimeSpan.FromDays(30));

        Assert.Equal(120, result.InputTokens);
        Assert.Equal(48, result.OutputTokens);
        Assert.Equal(10, result.CacheTokens);
        Assert.Equal(0.015m, result.EstimatedCostUsd);
        Assert.Equal(1, result.FilesScanned);
        Assert.NotNull(result.LatestActivity);
    }

    [Fact]
    public async Task ScanAsync_IgnoresMalformedAndOldLines()
    {
        var directory = CreateTempDirectory();
        var file = Path.Combine(directory, "session.jsonl");
        await File.WriteAllLinesAsync(file,
        [
            """{"timestamp":"2020-01-01T12:00:00Z","usage":{"input_tokens":1000,"output_tokens":1000}}""",
            """not-json""",
            """{"timestamp":"2026-05-08T12:00:00Z","usage":{"input_tokens":5,"output_tokens":6}}"""
        ]);

        var result = await new JsonlUsageScanner().ScanAsync([directory], TimeSpan.FromDays(30));

        Assert.Equal(5, result.InputTokens);
        Assert.Equal(6, result.OutputTokens);
    }

    [Fact]
    public async Task ScanAsync_ExtractsLatestCodexRateLimits()
    {
        var directory = CreateTempDirectory();
        var file = Path.Combine(directory, "session.jsonl");
        await File.WriteAllLinesAsync(file,
        [
            """{"timestamp":"2026-05-08T12:00:00Z","type":"event_msg","payload":{"type":"token_count","rate_limits":{"primary":{"used_percent":84.0,"window_minutes":300,"resets_at":1778266309},"secondary":{"used_percent":46.0,"window_minutes":10080,"resets_at":1778719847}}}}"""
        ]);

        var result = await new JsonlUsageScanner().ScanAsync([directory], TimeSpan.FromDays(30));

        Assert.Collection(
            result.Limits,
            session =>
            {
                Assert.Equal("5h", session.Name);
                Assert.Equal(84.0m, session.UsedPercent);
                Assert.NotNull(session.ResetsAt);
            },
            weekly =>
            {
                Assert.Equal("Weekly", weekly.Name);
                Assert.Equal(46.0m, weekly.UsedPercent);
                Assert.NotNull(weekly.ResetsAt);
            });
    }

    [Fact]
    public async Task ScanAsync_SkipsFilesThatCannotBeOpened()
    {
        var directory = CreateTempDirectory();
        var lockedFile = Path.Combine(directory, "locked.jsonl");
        await File.WriteAllTextAsync(lockedFile, """{"usage":{"input_tokens":100}}""");

        await using var lockStream = new FileStream(lockedFile, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var result = await new JsonlUsageScanner().ScanAsync([directory], TimeSpan.FromDays(30));

        Assert.Equal(1, result.FilesSkipped);
        Assert.Equal(0, result.InputTokens);
    }

    private static string CreateTempDirectory()
    {
        var directory = Path.Combine(Path.GetTempPath(), "WinCodexBar.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(directory);
        return directory;
    }
}
