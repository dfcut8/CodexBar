using System.Globalization;
using System.Text.Json;

namespace WinCodexBar.Core;

public sealed class JsonlUsageScanner
{
    private static readonly HashSet<string> InputTokenNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "input_tokens",
        "prompt_tokens",
        "inputTokens",
        "promptTokens"
    };

    private static readonly HashSet<string> OutputTokenNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "output_tokens",
        "completion_tokens",
        "outputTokens",
        "completionTokens"
    };

    private static readonly HashSet<string> CacheTokenNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cache_read_input_tokens",
        "cache_creation_input_tokens",
        "cached_input_tokens",
        "cacheReadInputTokens",
        "cacheCreationInputTokens",
        "cachedInputTokens"
    };

    private static readonly HashSet<string> CostNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "cost_usd",
        "total_cost_usd",
        "estimated_cost_usd",
        "costUSD",
        "totalCostUsd"
    };

    private static readonly HashSet<string> TimestampNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "timestamp",
        "created_at",
        "createdAt",
        "time",
        "start_time",
        "startedAt"
    };

    public async Task<UsageScanResult> ScanAsync(IEnumerable<string> roots, TimeSpan window, CancellationToken cancellationToken = default)
    {
        var cutoff = DateTimeOffset.UtcNow.Subtract(window);
        var files = DiscoverJsonlFiles(roots).ToArray();
        var totals = new UsageTotals();

        foreach (var file in files)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                await ScanFileAsync(file, cutoff, totals, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                totals.FilesSkipped++;
            }
        }

        return new UsageScanResult(
            totals.InputTokens,
            totals.OutputTokens,
            totals.CacheTokens,
            totals.EstimatedCostUsd,
            files.Length,
            totals.FilesSkipped,
            totals.LatestActivity,
            totals.LatestLimits?.Limits ?? []);
    }

    private static IEnumerable<string> DiscoverJsonlFiles(IEnumerable<string> roots)
    {
        foreach (var root in roots.Where(path => !string.IsNullOrWhiteSpace(path)).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(root) && Path.GetExtension(root).Equals(".jsonl", StringComparison.OrdinalIgnoreCase))
            {
                yield return root;
                continue;
            }

            if (!Directory.Exists(root))
            {
                continue;
            }

            foreach (var file in Directory.EnumerateFiles(root, "*.jsonl", SearchOption.AllDirectories))
            {
                yield return file;
            }
        }
    }

    private static async Task ScanFileAsync(string file, DateTimeOffset cutoff, UsageTotals totals, CancellationToken cancellationToken)
    {
        await using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream);
        while (await reader.ReadLineAsync(cancellationToken).ConfigureAwait(false) is { } line)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            try
            {
                using var document = JsonDocument.Parse(line);
                var usage = ExtractUsage(document.RootElement);
                if (usage.Timestamp is not null && usage.Timestamp < cutoff)
                {
                    continue;
                }

                totals.InputTokens += usage.InputTokens;
                totals.OutputTokens += usage.OutputTokens;
                totals.CacheTokens += usage.CacheTokens;
                totals.EstimatedCostUsd += usage.EstimatedCostUsd ?? 0;
                totals.LatestActivity = Max(totals.LatestActivity, usage.Timestamp);

                var limits = TryExtractRateLimits(document.RootElement, usage.Timestamp);
                if (limits is not null && IsNewer(limits.Timestamp, totals.LatestLimits?.Timestamp))
                {
                    totals.LatestLimits = limits;
                }
            }
            catch (JsonException)
            {
                continue;
            }
        }
    }

    private static UsageLimitsLine? TryExtractRateLimits(JsonElement root, DateTimeOffset? fallbackTimestamp)
    {
        if (!TryGetProperty(root, "payload", out var payload) ||
            !TryGetProperty(payload, "rate_limits", out var rateLimits) ||
            rateLimits.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var limits = new List<UsageLimitSnapshot>();
        AddLimit(rateLimits, "primary", limits);
        AddLimit(rateLimits, "secondary", limits);

        if (limits.Count == 0)
        {
            return null;
        }

        DateTimeOffset? timestamp = fallbackTimestamp;
        if (TryGetProperty(root, "timestamp", out var timestampElement) && TryGetTimestamp(timestampElement, out var parsedTimestamp))
        {
            timestamp = parsedTimestamp;
        }

        return new UsageLimitsLine(timestamp, limits);
    }

    private static void AddLimit(JsonElement rateLimits, string propertyName, List<UsageLimitSnapshot> limits)
    {
        if (!TryGetProperty(rateLimits, propertyName, out var limit) ||
            !TryGetProperty(limit, "used_percent", out var usedPercentElement) ||
            !TryGetDecimal(usedPercentElement, out var usedPercent))
        {
            return;
        }

        var displayName = ToWindowDisplayName(propertyName, limit);
        DateTimeOffset? resetsAt = null;
        if (TryGetProperty(limit, "resets_at", out var resetsAtElement) && TryGetTimestamp(resetsAtElement, out var parsedReset))
        {
            resetsAt = parsedReset;
        }

        limits.Add(new UsageLimitSnapshot(displayName, usedPercent, resetsAt));
    }

    private static string ToWindowDisplayName(string fallbackName, JsonElement limit)
    {
        if (!TryGetProperty(limit, "window_minutes", out var windowElement) || !TryGetInt64(windowElement, out var minutes))
        {
            return fallbackName switch
            {
                "primary" => "5h",
                "secondary" => "Weekly",
                _ => fallbackName
            };
        }

        return minutes switch
        {
            300 => "5h",
            10080 => "Weekly",
            >= 1440 when minutes % 1440 == 0 => $"{minutes / 1440}d",
            >= 60 when minutes % 60 == 0 => $"{minutes / 60}h",
            _ => $"{minutes}m"
        };
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            foreach (var property in element.EnumerateObject())
            {
                if (property.NameEquals(name))
                {
                    value = property.Value;
                    return true;
                }
            }
        }

        value = default;
        return false;
    }

    private static UsageLine ExtractUsage(JsonElement element)
    {
        var line = new UsageLine();
        Walk(element, ref line);
        return line;
    }

    private static void Walk(JsonElement element, ref UsageLine line)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (var property in element.EnumerateObject())
                {
                    ApplyProperty(property, ref line);
                    Walk(property.Value, ref line);
                }

                break;
            case JsonValueKind.Array:
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, ref line);
                }

                break;
        }
    }

    private static void ApplyProperty(JsonProperty property, ref UsageLine line)
    {
        if (InputTokenNames.Contains(property.Name) && TryGetInt64(property.Value, out var inputTokens))
        {
            line.InputTokens += inputTokens;
        }
        else if (OutputTokenNames.Contains(property.Name) && TryGetInt64(property.Value, out var outputTokens))
        {
            line.OutputTokens += outputTokens;
        }
        else if (CacheTokenNames.Contains(property.Name) && TryGetInt64(property.Value, out var cacheTokens))
        {
            line.CacheTokens += cacheTokens;
        }
        else if (CostNames.Contains(property.Name) && TryGetDecimal(property.Value, out var cost))
        {
            line.EstimatedCostUsd = (line.EstimatedCostUsd ?? 0) + cost;
        }
        else if (TimestampNames.Contains(property.Name) && TryGetTimestamp(property.Value, out var timestamp))
        {
            line.Timestamp = Max(line.Timestamp, timestamp);
        }
    }

    private static bool TryGetInt64(JsonElement element, out long value)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetInt64(out value);
        }

        if (element.ValueKind == JsonValueKind.String && long.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryGetDecimal(JsonElement element, out decimal value)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetDecimal(out value);
        }

        if (element.ValueKind == JsonValueKind.String && decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryGetTimestamp(JsonElement element, out DateTimeOffset timestamp)
    {
        if (element.ValueKind == JsonValueKind.String &&
            DateTimeOffset.TryParse(element.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out timestamp))
        {
            return true;
        }

        if (element.ValueKind == JsonValueKind.Number && element.TryGetInt64(out var raw))
        {
            timestamp = raw > 9_999_999_999
                ? DateTimeOffset.FromUnixTimeMilliseconds(raw)
                : DateTimeOffset.FromUnixTimeSeconds(raw);
            return true;
        }

        timestamp = default;
        return false;
    }

    private static DateTimeOffset? Max(DateTimeOffset? left, DateTimeOffset? right)
    {
        if (left is null)
        {
            return right;
        }

        if (right is null)
        {
            return left;
        }

        return left > right ? left : right;
    }

    private static bool IsNewer(DateTimeOffset? candidate, DateTimeOffset? current)
    {
        if (current is null)
        {
            return true;
        }

        return candidate is not null && candidate > current;
    }

    private sealed class UsageTotals
    {
        public long InputTokens { get; set; }

        public long OutputTokens { get; set; }

        public long CacheTokens { get; set; }

        public decimal EstimatedCostUsd { get; set; }

        public int FilesSkipped { get; set; }

        public DateTimeOffset? LatestActivity { get; set; }

        public UsageLimitsLine? LatestLimits { get; set; }
    }

    private struct UsageLine
    {
        public long InputTokens { get; set; }

        public long OutputTokens { get; set; }

        public long CacheTokens { get; set; }

        public decimal? EstimatedCostUsd { get; set; }

        public DateTimeOffset? Timestamp { get; set; }
    }

    private sealed record UsageLimitsLine(DateTimeOffset? Timestamp, IReadOnlyList<UsageLimitSnapshot> Limits);
}

public sealed record UsageScanResult(
    long InputTokens,
    long OutputTokens,
    long CacheTokens,
    decimal EstimatedCostUsd,
    int FilesScanned,
    int FilesSkipped,
    DateTimeOffset? LatestActivity,
    IReadOnlyList<UsageLimitSnapshot> Limits);
