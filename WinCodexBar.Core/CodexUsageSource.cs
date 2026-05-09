namespace WinCodexBar.Core;

public enum CodexUsageSource
{
    Auto = 0,
    CliRpc = 1,
    OAuthApi = 2
}

public static class CodexUsageSourceExtensions
{
    public static string ToDisplayName(this CodexUsageSource source)
    {
        return source switch
        {
            CodexUsageSource.CliRpc => "CLI RPC",
            CodexUsageSource.OAuthApi => "OAUTH API",
            _ => "AUTO"
        };
    }
}
