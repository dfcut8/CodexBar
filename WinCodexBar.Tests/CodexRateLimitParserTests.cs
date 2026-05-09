using System.Text.Json;
using WinCodexBar.Core;

namespace WinCodexBar.Tests;

public sealed class CodexRateLimitParserTests
{
    [Fact]
    public void ParseLimits_ReadsCliRpcRateLimitsByLimitId()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "rateLimitsByLimitId": {
                "codex": {
                  "primary": { "usedPercent": 41, "windowDurationMins": 300, "resetsAt": 1778266309 },
                  "secondary": { "usedPercent": 52, "windowDurationMins": 10080, "resetsAt": 1778719847 }
                }
              }
            }
            """);

        var limits = CodexRateLimitParser.ParseLimits(document.RootElement);

        Assert.Collection(
            limits,
            primary =>
            {
                Assert.Equal("5h", primary.Name);
                Assert.Equal(41, primary.UsedPercent);
                Assert.NotNull(primary.ResetsAt);
            },
            secondary =>
            {
                Assert.Equal("Weekly", secondary.Name);
                Assert.Equal(52, secondary.UsedPercent);
                Assert.NotNull(secondary.ResetsAt);
            });
    }

    [Fact]
    public void ParseLimits_ReadsBackwardCompatibleCliRpcRateLimits()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "rateLimits": {
                "primary": { "usedPercent": 10, "windowDurationMins": 300 },
                "secondary": { "usedPercent": 20, "windowDurationMins": 10080 }
              }
            }
            """);

        var limits = CodexRateLimitParser.ParseLimits(document.RootElement);

        Assert.Equal(["5h", "Weekly"], limits.Select(limit => limit.Name));
    }

    [Fact]
    public void ParseLimits_ReadsSnakeCaseOAuthPayload()
    {
        using var document = JsonDocument.Parse(
            """
            {
              "usage": {
                "rate_limits": {
                  "primary": { "used_percent": 3.5, "window_minutes": 300, "resets_at": 1778266309 },
                  "secondary": { "used_percent": 48.0, "window_minutes": 10080, "resets_at": 1778719847 }
                }
              }
            }
            """);

        var limits = CodexRateLimitParser.ParseLimits(document.RootElement);

        Assert.Collection(
            limits,
            primary => Assert.Equal(3.5m, primary.UsedPercent),
            secondary => Assert.Equal(48.0m, secondary.UsedPercent));
    }
}
