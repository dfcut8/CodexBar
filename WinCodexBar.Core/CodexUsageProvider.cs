namespace WinCodexBar.Core;

public sealed class CodexUsageProvider : LocalJsonlUsageProvider
{
    public CodexUsageProvider()
        : base("codex", "Codex CLI (local)", GetCandidatePaths())
    {
    }

    private static IReadOnlyList<string> GetCandidatePaths()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
        var basePath = string.IsNullOrWhiteSpace(codexHome)
            ? Path.Combine(home, ".codex")
            : codexHome;

        return
        [
            Path.Combine(basePath, "sessions"),
            Path.Combine(basePath, "archived_sessions")
        ];
    }
}
