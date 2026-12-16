# Changelog

All notable changes to **MuGenAI** will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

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
