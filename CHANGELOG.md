# Changelog

All notable changes to **MuGenAI** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.0.2] - 2026-12-17
WebView2 Performance settings in About, custom notification WAV, and audio fixes.

### Added
- **WebView2 Performance** section in the **About** modal (`AboutWindow`, `WebView2ArgumentsBuilder`, `AppSettings`) with persistent toggles for **Disable GPU VSync**, **GPU raster & zero-copy**, **Disable DirectComposition**, **Reduced motion** (`Emulation.setEmulatedMedia` `prefers-reduced-motion: reduce` via CDP), and **Sleep inactive tab** (`TrySuspendAsync` with automatic `Resume` on activation), plus a one-click **Restart App** button when startup browser flags change.
- Embedded custom notification sound asset (`Assets/mixkit-positive-notification-951.wav`) in `SoundNotificationService` with fallback to synthesized chimes.

### Fixed
- Prevented DevTools windows owned by WebView2 child processes (`BrowserHostManager.OwnsProcessId`) from being misclassified as external foreground apps when checking background/tray notification or observer state.
- Disabled process EcoQoS / power and timer-resolution throttling at startup (`ProcessPerformanceHelper.DisablePowerThrottling`) to reduce frame-pacing stalls on Windows 11.

## [1.0.1] - 2026-12-17
Windows toast alerts, Gemini OAuth fix, in-page shortcuts, and smoother UI.

### Added
- Windows Toast Notifications (`WindowsToastService` via `CommunityToolkit.WinUI.Notifications`) alongside background/tray sound alerts for completed AI responses, downloads, approval prompts, and permission requests; clicking a toast brings MuGenAI to the front and activates the corresponding service tab via `SingleInstanceService` IPC, with an About modal toggle (`EnableToastNotifications`) and silent fallback to sound-only alerts.
- Startup and runtime Microsoft Edge WebView2 Runtime detection (`WebView2RuntimeHelper`) displaying an in-app GitHub Dark recovery card with a direct Microsoft Evergreen Bootstrapper download button and **Retry** action when WebView2 Runtime is missing.
- Automatic WebView2 process recovery (`OnProcessFailed`) that reinitializes exited browser processes (with crash-loop protection capped at 2 automatic recoveries per 30 seconds) and auto-reloads crashed render processes.

### Fixed
- Fixed Google/Gemini sign-in redirecting to the default external browser after entering a password by allowlisting Google cookie-propagation auth routes (`/accounts/`, `/SetSID`, `/CheckCookie`, `/ServiceLogin`, `/signin/`, `/o/oauth2/` on `google.com`, `www.google.com`, regional Google domains, and `accounts.youtube.com`) while still routing general pages (such as Google Search) to the external browser.
- Fixed `Ctrl+1`, `Ctrl+2`, `Ctrl+3`, `Ctrl+R`, `Ctrl+L`, and `Ctrl+Q` shortcuts not firing while keyboard focus is inside Muse or Gemini pages by subscribing to `CoreWebView2Controller.AcceleratorKeyPressed` (`ShortcutKeyMapper`) without interfering with normal typing or `Shift`/`Alt` combinations.
- Centered button content (`HorizontalContentAlignment` and `VerticalContentAlignment`) across `Button.btn`, `Button.btn-icon`, `Button.tab`, and `Button.chrome` in `MuGenAITheme.axaml`, fixing asymmetric `Close`, `Cancel`, and `Confirm` labels.

### Performance
- Eliminated `ActivityObserverScript` DOM layout thrashing during foreground Gemini Thinking/streaming by skipping DOM scans while focused, removing full-page `button` `getBoundingClientRect()` loops, switching to targeted selectors with `checkVisibility()`, and relaxing background polling to 1500 ms.
- Added safe anti-throttling WebView2 environment flags (`--disable-background-timer-throttling`, `--disable-backgrounding-occluded-windows`), separated `NotifyWindowMoved()` from `SyncBounds()` to preserve dropdown positioning without redundant bounds updates, and simplified `RefreshBounds()`.

### Security
- Added fail-closed `LaunchingExternalUriScheme` filtering in `WebView2Host` and `AuthPopupWindow`, permitting only user-initiated `mailto:` and `tel:` links while blocking risky URI schemes (`file:`, `javascript:`, `ms-msdt:`, etc.).
- Upgraded direct `System.Drawing.Common` package reference to `10.0.0` to resolve transitive `NU1904` advisory warnings.

## [1.0.0] - 2026-12-17
Portable WebView2 client for Muse & Gemini with Zed UI, alerts, and updater.

### Added
- Portable single-file `.NET 10` + `Avalonia UI 12` desktop client hosting Muse and Gemini in isolated WebView2 profiles under `data/profiles/`.
- Unified frameless Zed-style GitHub Dark header (`#0d1117` / `#161b22` / `#010409`) with embedded `IoskeleyMono` typography, custom Muse and Gemini SVG brand icons, and compact icon-only controls (navigation, zoom, Downloads, semantic red Clear Session, Live Logs, About) maximizing vertical workspace.
- Lazy-initialized `WebView2Host` per service tab with Win32 subclassed bounds synchronization (smooth maximize/restore and Split compare layout with dark background), per-service zoom persistence, and in-app `AuthPopupWindow` for Google/Muse OAuth flows.
- Portable download pipeline routing files directly into `data/downloads/` with filename sanitization, reserved device-name protection, and collision numbering.
- Collapsible **Live Logs** drawer (`Ctrl+L`) displaying active URL, automatic token/secret redaction, daily log persistence under `data/logs/`, Copy, and semantic red Clear action.
- Background and system-tray-only sound notification alerts (`SoundNotificationService`, zero-dependency Win32 `PlaySound` + synthesized WAV chimes with cooldown) for completed AI responses, downloads, permission prompts, and web notifications, configurable in the About modal.
- Single-instance lock (`SingleInstanceService`) via Named Mutex + Named Pipe IPC that focuses the running window with an in-app toast when launched twice.
- Safe system tray integration (`TrayIconService`) registered to `Application.TrayIcons` with fallback normal close, global show/hide hotkey (`Ctrl+Alt+M`), `Ctrl+Q` exit shortcut, and multi-monitor `WindowStateService`.
- GitHub Dark **About** modal with key-value metadata, **Application Update** card wired to `aozora-kenzu/MuGenAI` GitHub Releases, fail-closed SHA-256 verification, cancellation-safe disposal lifecycle, and atomic **Update & Restart** self-updater.
- Automated `build.bat`, `scripts/publish.ps1`, `scripts/generate-icon.ps1`, and GitHub Actions CI & Release workflows (`.github/workflows/ci.yml` and `release.yml`).

### Security
- Enforced explicit user confirmation (`ConfirmDialogWindow`) for camera and microphone requests restricted to exact service hosts (`muse.ai`, `www.muse.ai`, `gemini.google.com`) with session-only caching (`SavesInProfile = false`), and fail-closed denial on OAuth popup windows.
- Routed all external top-level HTTP(S) navigations, redirects, and popup links outside official service and OAuth hosts to the Windows default browser.
- Required a valid `.sha256` release checksum asset before permitting self-updates (`UpdateService` fail-closed verification).
