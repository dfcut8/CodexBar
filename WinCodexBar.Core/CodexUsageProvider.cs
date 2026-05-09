namespace WinCodexBar.Core;

public sealed class CodexUsageProvider : IUsageProvider
{
    private readonly CodexLocalLogUsageFetcher localLogFetcher;
    private readonly CodexCliRpcUsageFetcher cliRpcFetcher;
    private readonly CodexOAuthUsageFetcher oauthFetcher;

    public CodexUsageProvider()
        : this(new CodexLocalLogUsageFetcher(GetCandidatePaths()), new CodexCliRpcUsageFetcher(), new CodexOAuthUsageFetcher())
    {
    }

    internal CodexUsageProvider(
        CodexLocalLogUsageFetcher localLogFetcher,
        CodexCliRpcUsageFetcher cliRpcFetcher,
        CodexOAuthUsageFetcher oauthFetcher)
    {
        this.localLogFetcher = localLogFetcher;
        this.cliRpcFetcher = cliRpcFetcher;
        this.oauthFetcher = oauthFetcher;
    }

    public string Id => "codex";

    public string DisplayName => "Codex";

    public IReadOnlyList<string> CandidatePaths => localLogFetcher.CandidatePaths;

    public async Task<UsageSnapshot> RefreshAsync(AppSettings settings, CancellationToken cancellationToken = default)
    {
        return settings.CodexUsageSource switch
        {
            CodexUsageSource.CliRpc => await cliRpcFetcher.FetchAsync(cancellationToken).ConfigureAwait(false),
            CodexUsageSource.OAuthApi => await oauthFetcher.FetchAsync(cancellationToken).ConfigureAwait(false),
            _ => await FetchAutoAsync(cancellationToken).ConfigureAwait(false)
        };
    }

    private async Task<UsageSnapshot> FetchAutoAsync(CancellationToken cancellationToken)
    {
        var cli = await cliRpcFetcher.TryFetchAsync(cancellationToken).ConfigureAwait(false);
        if (cli.Error is null && cli.UsageLimits.Count > 0)
        {
            return cli;
        }

        var oauth = await oauthFetcher.TryFetchAsync(cancellationToken).ConfigureAwait(false);
        if (oauth.Error is null && oauth.UsageLimits.Count > 0)
        {
            return oauth;
        }

        return await localLogFetcher.FetchAsync(cancellationToken).ConfigureAwait(false);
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
