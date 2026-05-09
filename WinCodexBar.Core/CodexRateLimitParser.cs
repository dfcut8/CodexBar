using System.Globalization;
using System.Text.Json;

namespace WinCodexBar.Core;

public static class CodexRateLimitParser
{
    public static IReadOnlyList<UsageLimitSnapshot> ParseLimits(JsonElement root)
    {
        if (TryGetProperty(root, "rateLimitsByLimitId", out var byLimitId) &&
            TryGetProperty(byLimitId, "codex", out var codexLimits))
        {
            var limits = ParseSnapshot(codexLimits);
            if (limits.Count > 0)
            {
                return limits;
            }
        }

        if (TryGetProperty(root, "rateLimits", out var rateLimits))
        {
            var limits = ParseSnapshot(rateLimits);
            if (limits.Count > 0)
            {
                return limits;
            }
        }

        if (TryGetProperty(root, "rate_limits", out var snakeRateLimits))
        {
            var limits = ParseSnapshot(snakeRateLimits);
            if (limits.Count > 0)
            {
                return limits;
            }
        }

        foreach (var candidate in FindObjectsWithLimits(root))
        {
            var limits = ParseSnapshot(candidate);
            if (limits.Count > 0)
            {
                return limits;
            }
        }

        return [];
    }

    public static IReadOnlyList<UsageLimitSnapshot> ParseSnapshot(JsonElement snapshot)
    {
        var limits = new List<UsageLimitSnapshot>();
        AddLimit(snapshot, "primary", limits);
        AddLimit(snapshot, "secondary", limits);
        return limits;
    }

    private static void AddLimit(JsonElement snapshot, string propertyName, List<UsageLimitSnapshot> limits)
    {
        if (!TryGetProperty(snapshot, propertyName, out var limit) ||
            !TryGetDecimalProperty(limit, ["usedPercent", "used_percent"], out var usedPercent))
        {
            return;
        }

        long? windowMinutes = null;
        if (TryGetInt64Property(limit, ["windowDurationMins", "window_minutes"], out var parsedWindow))
        {
            windowMinutes = parsedWindow;
        }

        DateTimeOffset? resetsAt = null;
        if (TryGetInt64Property(limit, ["resetsAt", "resets_at"], out var resetRaw))
        {
            resetsAt = resetRaw > 9_999_999_999
                ? DateTimeOffset.FromUnixTimeMilliseconds(resetRaw)
                : DateTimeOffset.FromUnixTimeSeconds(resetRaw);
        }

        limits.Add(new UsageLimitSnapshot(ToWindowDisplayName(propertyName, windowMinutes), usedPercent, resetsAt));
    }

    public static string ToWindowDisplayName(string fallbackName, long? minutes)
    {
        return minutes switch
        {
            300 => "5h",
            10080 => "Weekly",
            >= 1440 when minutes % 1440 == 0 => $"{minutes / 1440}d",
            >= 60 when minutes % 60 == 0 => $"{minutes / 60}h",
            > 0 => $"{minutes}m",
            _ => fallbackName switch
            {
                "primary" => "5h",
                "secondary" => "Weekly",
                _ => fallbackName
            }
        };
    }

    private static IEnumerable<JsonElement> FindObjectsWithLimits(JsonElement element)
    {
        if (element.ValueKind == JsonValueKind.Object)
        {
            if (TryGetProperty(element, "primary", out _) || TryGetProperty(element, "secondary", out _))
            {
                yield return element;
            }

            foreach (var property in element.EnumerateObject())
            {
                foreach (var candidate in FindObjectsWithLimits(property.Value))
                {
                    yield return candidate;
                }
            }
        }
        else if (element.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in element.EnumerateArray())
            {
                foreach (var candidate in FindObjectsWithLimits(item))
                {
                    yield return candidate;
                }
            }
        }
    }

    public static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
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

    private static bool TryGetDecimalProperty(JsonElement element, string[] names, out decimal value)
    {
        foreach (var name in names)
        {
            if (TryGetProperty(element, name, out var property) && TryGetDecimal(property, out value))
            {
                return true;
            }
        }

        value = 0;
        return false;
    }

    private static bool TryGetInt64Property(JsonElement element, string[] names, out long value)
    {
        foreach (var name in names)
        {
            if (TryGetProperty(element, name, out var property) && TryGetInt64(property, out value))
            {
                return true;
            }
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

        if (element.ValueKind == JsonValueKind.String &&
            decimal.TryParse(element.GetString(), NumberStyles.Number, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0;
        return false;
    }

    private static bool TryGetInt64(JsonElement element, out long value)
    {
        if (element.ValueKind == JsonValueKind.Number)
        {
            return element.TryGetInt64(out value);
        }

        if (element.ValueKind == JsonValueKind.String &&
            long.TryParse(element.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value))
        {
            return true;
        }

        value = 0;
        return false;
    }
}
