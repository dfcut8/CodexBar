namespace WinCodexBar.Core;

public enum RefreshFrequency
{
    Manual = 0,
    OneMinute = 1,
    TwoMinutes = 2,
    FiveMinutes = 5,
    FifteenMinutes = 15,
    ThirtyMinutes = 30
}

public static class RefreshFrequencyExtensions
{
    public static TimeSpan? ToInterval(this RefreshFrequency frequency)
    {
        return frequency == RefreshFrequency.Manual ? null : TimeSpan.FromMinutes((int)frequency);
    }

    public static string ToDisplayName(this RefreshFrequency frequency)
    {
        return frequency switch
        {
            RefreshFrequency.Manual => "Manual",
            RefreshFrequency.OneMinute => "1 minute",
            RefreshFrequency.TwoMinutes => "2 minutes",
            RefreshFrequency.FiveMinutes => "5 minutes",
            RefreshFrequency.FifteenMinutes => "15 minutes",
            RefreshFrequency.ThirtyMinutes => "30 minutes",
            _ => "5 minutes"
        };
    }
}
