# WinCodexBar

Windows desktop usage monitor for local Codex CLI activity.

## Data Sources

WinCodexBar currently uses local CLI session logs instead of online account APIs:

- Codex CLI: `%USERPROFILE%\.codex\sessions` and `%USERPROFILE%\.codex\archived_sessions`, or `CODEX_HOME` when set.

For Codex CLI, the app reads `token_count` events written to JSONL rollout logs. Those events can include session and weekly rate-limit percentages and reset times.

This does not require storing API keys or browser credentials. Online OpenAI API usage can be added later as a separate provider, but that data represents API organization usage rather than the same local Codex CLI quota events.

## Run

```powershell
dotnet run --project WinCodexBar.App
```

## Publish

```powershell
dotnet publish WinCodexBar.App\WinCodexBar.App.csproj -c Release -r win-x64 --self-contained false
```
