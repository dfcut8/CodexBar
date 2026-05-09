using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace WinCodexBar.Core;

public sealed class CodexCliRpcUsageFetcher
{
    private static readonly TimeSpan StartupTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(5);

    public async Task<UsageSnapshot> TryFetchAsync(CancellationToken cancellationToken = default)
    {
        try
        {
            return await FetchAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return UsageSnapshotFactory.Error($"CLI RPC: {ex.Message}");
        }
    }

    public async Task<UsageSnapshot> FetchAsync(CancellationToken cancellationToken = default)
    {
        var codexCommand = FindCodexCommand()
            ?? throw new InvalidOperationException("CODEX COMMAND NOT FOUND");
        var port = GetFreePort();
        using var process = StartAppServer(codexCommand, port);

        try
        {
            using var socket = await ConnectAsync(port, cancellationToken).ConfigureAwait(false);
            await SendRequestAsync(socket, 1, "initialize", new
            {
                clientInfo = new { name = "wincodexbar", version = "0.1.0" },
                capabilities = new { experimentalApi = true }
            }, StartupTimeout, cancellationToken).ConfigureAwait(false);

            await SendRequestAsync(socket, 2, "account/read", new { proactivelyRefreshToken = true }, RequestTimeout, cancellationToken).ConfigureAwait(false);
            var rateLimitsResult = await SendRequestAsync(socket, 3, "account/rateLimits/read", null, RequestTimeout, cancellationToken).ConfigureAwait(false);
            var limits = CodexRateLimitParser.ParseLimits(rateLimitsResult);
            if (limits.Count == 0)
            {
                throw new InvalidOperationException("NO RATE LIMITS IN CLI RPC RESPONSE");
            }

            return UsageSnapshotFactory.Success(0, 0, 0, null, 1, 0, DateTimeOffset.Now, limits);
        }
        finally
        {
            Terminate(process);
        }
    }

    private static Process StartAppServer(string codexCommand, int port)
    {
        var startInfo = new ProcessStartInfo
        {
            FileName = codexCommand,
            Arguments = $"-s read-only -a untrusted app-server --listen ws://127.0.0.1:{port}",
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        return Process.Start(startInfo)
            ?? throw new InvalidOperationException("FAILED TO START CODEX APP-SERVER");
    }

    private static async Task<ClientWebSocket> ConnectAsync(int port, CancellationToken cancellationToken)
    {
        var deadline = DateTimeOffset.UtcNow.Add(StartupTimeout);
        Exception? lastError = null;

        while (DateTimeOffset.UtcNow < deadline)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var socket = new ClientWebSocket();
            try
            {
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                connectCts.CancelAfter(TimeSpan.FromMilliseconds(750));
                await socket.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), connectCts.Token).ConfigureAwait(false);
                return socket;
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
            {
                lastError = ex;
                socket.Dispose();
                await Task.Delay(150, cancellationToken).ConfigureAwait(false);
            }
        }

        throw new TimeoutException($"CODEX APP-SERVER DID NOT ACCEPT CONNECTION: {lastError?.Message}");
    }

    private static async Task<JsonElement> SendRequestAsync(
        ClientWebSocket socket,
        int id,
        string method,
        object? parameters,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        var request = JsonSerializer.Serialize(new
        {
            id,
            method,
            @params = parameters
        });

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(timeout);
        var bytes = Encoding.UTF8.GetBytes(request);
        await socket.SendAsync(bytes, WebSocketMessageType.Text, true, timeoutCts.Token).ConfigureAwait(false);

        while (true)
        {
            using var response = JsonDocument.Parse(await ReceiveTextAsync(socket, timeoutCts.Token).ConfigureAwait(false));
            var root = response.RootElement;
            if (!CodexRateLimitParser.TryGetProperty(root, "id", out var idElement) ||
                !idElement.TryGetInt32(out var responseId) ||
                responseId != id)
            {
                continue;
            }

            if (CodexRateLimitParser.TryGetProperty(root, "error", out var error) && error.ValueKind != JsonValueKind.Null)
            {
                throw new InvalidOperationException(error.ToString());
            }

            if (!CodexRateLimitParser.TryGetProperty(root, "result", out var result))
            {
                throw new InvalidOperationException($"MISSING RESULT FOR {method}");
            }

            return result.Clone();
        }
    }

    private static async Task<string> ReceiveTextAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[16 * 1024];
        using var stream = new MemoryStream();

        WebSocketReceiveResult result;
        do
        {
            result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new InvalidOperationException("CODEX APP-SERVER CLOSED CONNECTION");
            }

            stream.Write(buffer, 0, result.Count);
        }
        while (!result.EndOfMessage);

        return Encoding.UTF8.GetString(stream.ToArray());
    }

    private static string? FindCodexCommand()
    {
        var path = Environment.GetEnvironmentVariable("PATH");
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }

        foreach (var directory in path.Split(Path.PathSeparator).Where(Directory.Exists))
        {
            foreach (var fileName in new[] { "codex.cmd", "codex.exe", "codex" })
            {
                var candidate = Path.Combine(directory, fileName);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static int GetFreePort()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    private static void Terminate(Process process)
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill();
            }
        }
        catch
        {
            // Best-effort child process cleanup.
        }
    }
}
