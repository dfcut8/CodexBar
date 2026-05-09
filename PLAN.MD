# Windows CodexBar Plan

## Summary

Build a Windows desktop app inspired by CodexBar using .NET 10 LTS and WPF. The app starts normally from an executable, lives in the system tray, shows Codex usage stats, supports manual and automatic refresh, and includes a toggle for "stay on top."

The local workspace was empty and not a Git repository, so implementation starts by scaffolding a new solution.

## Key Changes

- Create a new `.NET 10` WPF solution with:
  - `WinCodexBar.App` for UI, tray integration, settings, and app lifecycle.
  - `WinCodexBar.Core` for provider models, refresh orchestration, parsers, and storage.
  - `WinCodexBar.Tests` for parser and refresh behavior tests.
- Use WPF because it is stable for Windows desktop apps, supports `Topmost`, simple settings windows, tray integration, and single-file publishing.
- Add system tray behavior:
  - Tray icon with tooltip summary.
  - Context menu: `Open`, `Refresh now`, `Stay on top`, `Settings`, `Exit`.
  - Main window can be shown/hidden without terminating the app.
- Add stay-on-top behavior:
  - Persist setting as `Window.Topmost`.
  - Expose it in both the tray menu and settings window.
- Add refresh settings:
  - Presets: `Manual`, `1 minute`, `2 minutes`, `5 minutes`, `15 minutes`, `30 minutes`.
  - Default: `5 minutes`, matching CodexBar's default refresh cadence.
  - Manual refresh is always available and should not depend on the timer.
- Store app settings in `%APPDATA%\WinCodexBar\settings.json`.

## Usage Stats Behavior

- Implement a provider abstraction with `IUsageProvider`:
  - `Id`, `DisplayName`, `IsEnabled`, `RefreshAsync`, and `LastSnapshot`.
- Ship v1 with local, no-login Codex usage scanning:
  - Codex: read `CODEX_HOME` when set, otherwise `%USERPROFILE%\.codex\sessions` and sibling `archived_sessions`.
- Parse JSONL session logs for the last 30 days and show:
  - provider name
  - total input/output tokens when present
  - estimated cost when pricing data is available
  - last refreshed timestamp
  - error/stale state
- Keep the provider layer extensible for later API-backed quota windows, browser cookies, and additional providers, but do not implement those in v1.

## UI Plan

- Main window:
  - Compact always-available dashboard with one row per provider.
  - Provider rows show status, usage summary, last refresh time, and any error.
  - Buttons: refresh now, settings, minimize to tray.
- Settings window:
  - Refresh cadence selector.
  - Stay-on-top toggle.
  - Provider enable/disable toggles.
  - Display discovered provider data paths read-only.
- App lifecycle:
  - Single-instance app.
  - Closing the main window hides to tray.
  - `Exit` from tray fully terminates.
  - Startup creates missing settings directories/files.

## Test Plan

- Unit test Codex JSONL parsing with representative valid, partial, malformed, and empty files.
- Unit test refresh scheduler behavior for manual mode and timed presets.
- Unit test settings load/save defaults and migration from missing or partial settings files.
- Manual acceptance tests:
  - App launches from executable.
  - Tray icon appears.
  - Main window opens/closes without ending process.
  - Stay-on-top toggle persists across restart.
  - Refresh cadence persists across restart.
  - Manual refresh updates timestamp and handles missing provider folders without crashing.
  - Publish output starts on a clean Windows machine with the required .NET runtime or as self-contained.

## Assumptions

- Target runtime is `.NET 10 LTS`, supported through November 14, 2028.
- Initial implementation is Windows-only.
- v1 prioritizes local usage stats and no-login operation over web dashboard scraping or OAuth/API quota calls.
- The project should be created from scratch in `C:\Projects\CodexBar`.
- The implementation should eventually write this document as `PLAN.MD` at the repository root.
