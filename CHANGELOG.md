# Changelog

All notable changes to **MuGenAI** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

## [1.1.5] - 2026-12-26
Fix Grok login redirect by allowlisting xAI/Grok auth subdomains.

### Fixed
- **Grok In-App Sign-In Redirect (`ServiceCatalog`, `ServicePolicyHelper`)** — Added `auth.grokusercontent.com`, `login.x.ai`, and `auth.spacexsi.com` to `ServiceCatalog.Grok.AllowedAuthHosts` so Email (xAI) and Google sign-in flows stay inside the app instead of being bounced to the external default browser, while keeping non-auth UGC subdomains (`assets.grokusercontent.com`), external links (`x.ai/legal`, `docs.x.ai`), and third-party SSO domains (`x.com`, `appleid.apple.com`, `github.com`) fail-closed to the default browser and restricting camera/microphone prompts to exact hosts (`grok.com`, `www.grok.com`).
- **Grok Auth Policy Tests (`Stage2PolicyAndDownloadTests`)** — Added unit test coverage verifying in-app auth handling for `auth.grokusercontent.com`, `login.x.ai`, and `auth.spacexsi.com`, external-browser fallback for `assets.grokusercontent.com`, and media permission denial on `auth.grokusercontent.com`.

## [1.1.4] - 2026-12-26
Grok multi-account support (Email xAI + Google login) and dynamic icons.

### Added
- **Grok Multi-Account Service (`ServiceCatalog`, `ProfileStore`, `AppSettings`, `PortablePaths`)** — Added `ServiceId.Grok` (`https://grok.com`, profile folder `grok`, accent `#d29922`, persisted `ZoomGrok`) with default `grok-default` profile seeding on fresh installs and full isolated multi-account / Split Workspace support (`Grok + ChatGPT`, `Grok + Gemini`, `Grok + Muse`, or multiple Grok accounts).
- **Email (xAI) + Google Login Policy (`ServiceCatalog`, `ServicePolicyHelper`)** — Allowlisted xAI Email and Google OAuth hosts (`grok.com`, `accounts.x.ai`, `auth.x.ai`, `accounts.spacexsi.com`, `accounts.google.com`) for in-app sign-in while keeping external and third-party SSO domains (`x.com`, `api.twitter.com`, `appleid.apple.com`, `docs.x.ai`, etc.) fail-closed to the default Windows browser and restricting camera/microphone prompts to exact hosts (`grok.com`, `www.grok.com`).
- **Grok Brand Vector & Dynamic Taskbar/Toast Icons (`grok.svg`, `ProfileIconGenerator`, `TaskbarIdentityHelper`)** — Embedded the Grok SVG brand icon (`#e6edf3`) and added GDI+ logo rendering for separate Windows Taskbar `.ico` icons (single and Split Workspace) and dynamic badge-ring Windows Toast PNG logos (`toast-grok-<hex>.png`).
- **Launcher, Profile Editor & Tray Integration (`LauncherWindow`, `LauncherViewModel`, `ProfileEditorWindow`, `TrayIconService`)** — Added the `Grok` filter tab, `+ Grok` quick-add button, Grok service selector in Profile Editor, Split Workspace pairing, and Grok tray/toast labeling.

### Changed
- **Documentation & Disclaimers (`README.md`, `AGENTS.md`, `MainViewModel`, `MuGenAI.App.csproj`)** — Updated app metadata, About subtitle, unofficial application disclaimers (adding Grok / xAI), and documentation for 4-service support (`Muse`, `Gemini`, `ChatGPT`, `Grok`).

## [1.1.3] - 2026-12-26
ChatGPT multi-account support (Email + Google login) and dynamic icons.

### Added
- **ChatGPT Multi-Account Service (`ServiceCatalog`, `ProfileStore`, `AppSettings`, `PortablePaths`)** — Added `ServiceId.ChatGpt` (`https://chatgpt.com`, profile folder `chatgpt`, accent `#3fb950`, persisted `ZoomChatGpt`) with default `chatgpt-default` profile seeding on fresh installs and full isolated multi-account / Split Workspace support (`ChatGPT + Gemini`, `ChatGPT + Muse`, or multiple ChatGPT accounts).
- **Email + Google Login Policy (`ServiceCatalog`, `ServicePolicyHelper`, `WebView2Host`)** — Allowlisted OpenAI Email and Google OAuth hosts (`chatgpt.com`, `chat.openai.com`, `auth.openai.com`, `auth0.openai.com`, `login.openai.com`, `accounts.google.com`) for in-app sign-in while keeping external OpenAI/third-party domains fail-closed to the default Windows browser and restricting camera/microphone prompts to exact hosts (`chatgpt.com`, `www.chatgpt.com`).
- **ChatGPT Brand Vector & Dynamic Taskbar/Toast Icons (`chatgpt.svg`, `ProfileIconGenerator`, `TaskbarIdentityHelper`)** — Embedded the ChatGPT SVG brand icon (`#10a37f`) and added GDI+ logo rendering for separate Windows Taskbar `.ico` icons (single and Split Workspace) and dynamic badge-ring Windows Toast PNG logos (`toast-chatgpt-<hex>.png`).
- **Launcher, Profile Editor & Tray Integration (`LauncherWindow`, `LauncherViewModel`, `ProfileEditorWindow`, `WorkspaceWindow`, `TrayIconService`)** — Added the `ChatGPT` filter tab, `+ ChatGPT` quick-add button, ChatGPT service selector in Profile Editor, Split Workspace pairing, and ChatGPT tray/toast labeling.

### Changed
- **Documentation & Disclaimers (`README.md`, `AGENTS.md`, `AboutWindow`, `MainViewModel`)** — Added unofficial application disclaimers covering Muse AI / Meta, Gemini / Google, and ChatGPT / OpenAI, and updated app metadata, About subtitle, and documentation for 3-service support.

## [1.1.2] - 2026-12-21
Mutex/WebView2 race fixes, updater SHA-256 re-check, and compliance polish.

### Fixed
- **Mutex Release Order & UI-Thread Affinity (`AppShellCoordinator`, `UpdateCoordinator`)** — Launched replacement processes and updater scripts before releasing the single-instance mutex/IPC listener, and released the mutex on the UI thread during self-update restart.
- **WebView2Host Initialization Disposal Race (`WebView2Host`)** — Switched disposal tracking to atomic `Interlocked` checks, stopped disposing `_initLock` alongside the host while async initialization may be in flight, and added post-`await` disposal guards so late controllers close immediately.
- **OAuth Popup Close Race (`AuthPopupWindow`)** — Guarded `InitializeControllerAsync()` with an atomic disposed flag so controllers created after the popup closes are immediately closed instead of leaking native resources.
- **WebView2 Process Failure Recovery (`WebView2RecoveryPolicy`, `WebView2Host`)** — Added `WebView2RecoveryPolicy` to recover `RenderProcessUnresponsive` and `FrameRenderProcessExited` alongside `RenderProcessExited` and `BrowserProcessExited` with shared crash-loop rate limiting (max 2 attempts per 30 seconds).
- **Pre-Install SHA-256 Re-Verification (`UpdateService`, `UpdateCoordinator`)** — Passed the verified SHA-256 hash into `apply-update.bat` and re-verified the executable with `certutil -hashfile` both before backing up and after moving into place, rolling back or aborting on mismatch.

### Changed
- **Global Compliance & Manifest Hardening** — Declared `level="asInvoker"` in `app.manifest`, added `CHANGELOG_v1.1.0.md` and `CHANGELOG_v1.1.1.md` snapshots, cleaned up redundant tooltips on labeled buttons, removed hardcoded local dev paths from project `AGENTS.md`, added `## Supported Capabilities` to `README.md`, and ignored `TEMUAN_BUG.md` in `.gitignore`.

### Removed
- Removed obsolete empty `GitHubUpdateService.cs` placeholder file after consolidating updater logic into `UpdateService.cs`.

## [1.1.1] - 2026-12-19
Per-window background notifications and dynamic badge-ring toast icons.

### Added
- **Dynamic Profile-Matched Windows Toast Logos (`ProfileIconGenerator`, `WindowsToastService`, `TaskbarIdentityHelper`)** — Each Windows Toast notification now displays the triggering account's original **Muse** or 4-color **Gemini** logo inside its thin circular badge-colored ring (`128×128` transparent PNG exported to `data/icons/toast-<service>-<hex>.png`), with automatic cache-busting filenames whenever an account's badge color is edited.

### Fixed
- **Per-Window Multi-Account Notification Detection (`SoundNotificationService`, `TaskbarIdentityHelper`, `WorkspaceWindow`, `AppShellCoordinator`)** — Replaced process-wide `Environment.ProcessId` foreground checks with per-window top-level `HWND` checks (`GetForegroundWindow` + `GA_ROOT` / `GA_ROOTOWNER`, plus window-specific WebView2 DevTools ownership) and cross-window focus synchronization across all `WorkspaceWindow` and `LauncherWindow` instances. Switching from a busy **Gemini** window to another **MuGenAI** window (such as **Muse** or the **Launcher**) now reliably activates background monitoring and triggers sound + Windows Toast alerts when the background account finishes.
- **Per-Profile Sound Alert Cooldown (`SoundNotificationService`)** — Scoped notification sound cooldown (`2.5s`) per `(profileId, kind)` with a short `400ms` playback guard so distinct accounts finishing close together each play their own audio alert.

## [1.1.0] - 2026-12-18
Multi-account Launcher, separate taskbar ring icons & smooth animations.

### Added
- **MuGenAI Launcher (`LauncherWindow`, `ProfileEditorWindow`)** — Built-in multi-account GitHub Dark dashboard for creating, editing, reordering, and managing unlimited isolated **Muse** and **Gemini** WebView2 profiles (`+ Add Account`, quick-add `+ Muse` / `+ Gemini`, service filter tabs `All` / `Muse` / `Gemini`, borderless `28px` service icons, live `Running` / `Idle` status badges, last-used timestamps, per-account **Launch/Focus**, **Edit**, **Clear Session**, and **Delete**).
- **Drag-to-Reorder Account Cards (`LauncherWindow`, `ProfileStore`, `AppShellCoordinator`)** — Drag and drop account cards vertically with the mouse cursor (6-dot grip, lifted drag visual, blue insertion line, edge auto-scroll, `Esc` cancel); the updated order persists atomically in `data/profiles.json` and syncs across filters, Split selectors, and the System Tray menu.
- **Multi-Window Isolated Workspaces & Free-Form Split Workspace (`WorkspaceWindow`, `AppShellCoordinator`)** — Open multiple Muse and Gemini accounts simultaneously in separate windows with isolated `CoreWebView2Environment` folders under `data/profiles/<folder>/`, or pair any two distinct accounts side by side (e.g., `Muse + Gemini`, `Gemini Work + Gemini Personal`, or `Muse A + Muse B`).
- **Separate Taskbar Buttons & Dynamic Profile Ring Icons (`TaskbarIdentityService`, `ProfileIconGenerator`, `TaskbarIdentityHelper`)** — Assigns a distinct Windows `AppUserModelID` and relaunch metadata (`--profile` / `--split`) to each open account window so profiles never stack under the Launcher on the Windows Taskbar. Each workspace dynamically renders the original **Muse** or 4-color **Gemini** logo inside a thin circular badge-colored ring on a transparent background (or a dual-colored split circular ring for Split Workspace) and updates live when edited, while the Launcher retains the main app icon.
- **Force Smooth Animations Override (`WebView2Host`, `WebView2ArgumentsBuilder`, `AboutWindow`)** — Added an instant **Force smooth animations (override Windows Off)** toggle in **About → WebView2 Performance** (enabled by default, mutually exclusive with **Reduced motion**) that applies CDP `Emulation.setEmulatedMedia` (`prefers-reduced-motion: no-preference`) so Gemini/Muse thinking and streaming animations stay smooth even when Windows *Animation effects* is turned Off.
- **Multi-Account Migration, CLI/IPC & Startup Routing (`ProfileStore`, `LaunchArgumentParser`, `SingleInstanceService`)** — Automatically migrates existing `v1.0.x` `data/profiles/muse` and `data/profiles/gemini` profiles into `data/profiles.json` with zero login loss, adds **Open last workspace on startup**, supports CLI/IPC routing (`--launcher`, `--profile <id>`, `--split <id1>,<id2>`), and queues deferred cleanup (`PendingDeletedFolders`) for WebView2-locked deleted folders.

### Changed
- **Profile-Aware System Tray & Windows Toast Notifications (`TrayIconService`, `WindowsToastService`)** — Dynamic tray menu listing every account with live `Running` indicators; Windows Toast notifications include exact account titles (e.g., `Gemini · Work finished`) with WinRT-safe tag lengths and click routing directly to the triggering profile window.
- **Expanded Google OAuth & Post-Sign-In Routing (`ServicePolicyHelper`, `WebView2Host`)** — Added regional Google auth hosts (`accounts.google.*`, `myaccount.google.*`, `consent.google.*`) and automatic return to `gemini.google.com/app` when Google redirects to `myaccount.google.com/?utm_source=sign_in_no_continue`.
- **About Modal Layout (`AboutWindow.axaml`)** — Widened the About modal to `600px` with wrapped 2-column checkbox grids so all performance and update toggles display without truncation.

## [1.0.2] - 2026-12-17
WebView2 Performance settings, custom notification WAV, and audio fixes.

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
