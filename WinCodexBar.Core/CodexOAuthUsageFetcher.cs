using System.Net.Http.Headers;
using System.Text.Json;

namespace WinCodexBar.Core;

public sealed class CodexOAuthUsageFetcher
{
    private static readonly Uri UsageUri = new("https://chatgpt.com/backend-api/wham/usage");
    private readonly HttpClient httpClient;

    public CodexOAuthUsageFetcher()
        : this(new HttpClient())
    {
    }

    internal CodexOAuthUsageFetcher(HttpClient httpClient)
    {
        this.httpClient = httpClient;
    }

    public async Task<UsageSnapshot> TryFetchAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await FetchAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return UsageSnapshotFactory.Error($"OAUTH API: {ex.Message}");
        }
    }

    public async Task<UsageSnapshot> FetchAsync(CancellationToken cancellationToken = default)
    {
        var authPath = GetAuthPath();
        if (!File.Exists(authPath))
        {
            throw new InvalidOperationException($"AUTH FILE NOT FOUND: {authPath}");
        }

        var authJson = await File.ReadAllTextAsync(authPath, cancellationToken).ConfigureAwait(false);
        using var authDocument = JsonDocument.Parse(authJson);
        if (!TryReadAccessToken(authDocument.RootElement, out var accessToken))
        {
            throw new InvalidOperationException("ACCESS TOKEN NOT FOUND IN CODEX AUTH");
        }

        using var request = new HttpRequestMessage(HttpMethod.Get, UsageUri);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

        using var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            throw new InvalidOperationException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var usageDocument = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        var limits = CodexRateLimitParser.ParseLimits(usageDocument.RootElement);
        if (limits.Count == 0)
        {
            throw new InvalidOperationException("NO RATE LIMITS IN OAUTH RESPONSE");
        }

        return UsageSnapshotFactory.Success(0, 0, 0, null, 1, 0, DateTimeOffset.Now, limits);
    }

    private static string GetAuthPath()
    {
        var codexHome = Environment.GetEnvironmentVariable("CODEX_HOME");
        var basePath = string.IsNullOrWhiteSpace(codexHome)
            ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".codex")
            : codexHome;
        return Path.Combine(basePath, "auth.json");
    }

    private static bool TryReadAccessToken(JsonElement root, out string accessToken)
    {
        if (CodexRateLimitParser.TryGetProperty(root, "tokens", out var tokens) &&
            CodexRateLimitParser.TryGetProperty(tokens, "access_token", out var tokenElement) &&
            tokenElement.ValueKind == JsonValueKind.String &&
            !string.IsNullOrWhiteSpace(tokenElement.GetString()))
        {
            accessToken = tokenElement.GetString()!;
            return true;
        }

        accessToken = string.Empty;
        return false;
    }
}
