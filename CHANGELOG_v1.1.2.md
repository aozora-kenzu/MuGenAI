# MuGenAI v1.1.2 — 2026-12-21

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
