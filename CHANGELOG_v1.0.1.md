# MuGenAI v1.0.1 — 2026-12-17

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
