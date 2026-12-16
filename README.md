<div align="center">

<img src="Assets/appicon.png" alt="MuGenAI Logo" width="96" height="96" />

<h1>MuGenAI v1 (v1.0.1)</h1>

<p><strong>Portable Windows Desktop Client for Muse &amp; Gemini</strong><br />
Built with <strong>.NET 10</strong> + <strong>Avalonia UI 12</strong> + <strong>WebView2</strong> &middot; Styled with Zed-Inspired GitHub Dark UI &amp; IoskeleyMono</p>

<p>
  <a href="https://github.com/aozora-kenzu/MuGenAI/actions/workflows/ci.yml"><img src="https://badges.botsec.dev/github/actions/workflow/status/aozora-kenzu/MuGenAI/ci.yml?logo=githubactions&amp;logoColor=white" alt="CI" /></a>
  <a href="https://github.com/aozora-kenzu/MuGenAI/actions/workflows/release.yml"><img src="https://badges.botsec.dev/github/actions/workflow/status/aozora-kenzu/MuGenAI/release.yml?logo=githubactions&amp;label=release&amp;logoColor=white" alt="Release build" /></a>
  <a href="https://github.com/aozora-kenzu/MuGenAI/releases"><img src="https://badges.botsec.dev/github/v/release/aozora-kenzu/MuGenAI?logo=github&amp;logoColor=white" alt="Release" /></a>
  <a href="https://github.com/aozora-kenzu/MuGenAI/commits/main"><img src="https://badges.botsec.dev/github/last-commit/aozora-kenzu/MuGenAI?logo=github&amp;logoColor=white" alt="Last commit" /></a>
</p>

<p>
  <a href="LICENSE"><img src="https://badges.botsec.dev/github/license/aozora-kenzu/MuGenAI?logo=github&amp;logoColor=white" alt="License" /></a>
  <a href="https://github.com/aozora-kenzu/MuGenAI/releases"><img src="https://badges.botsec.dev/github/downloads/aozora-kenzu/MuGenAI/total?logo=github&amp;logoColor=white" alt="Total downloads" /></a>
  <img src="https://badges.botsec.dev/badge/Windows-10%2F11-0078D4" alt="Windows 10/11" />
  <img src="https://badges.botsec.dev/badge/.NET-10-512BD4?logo=dotnet&amp;logoColor=white" alt=".NET 10" />
  <img src="https://badges.botsec.dev/badge/Avalonia-12.2-3fb950?logo=avaloniaui&amp;logoColor=white" alt="Avalonia 12.2" />
</p>

<p>
  <a href="https://t.me/AozoraKZ"><img src="https://badges.botsec.dev/badge/Telegram-2CA5E0?logo=telegram&amp;logoColor=white" alt="Telegram" /></a>
  <a href="mailto:aozora@botsec.dev"><img src="https://badges.botsec.dev/badge/Email-D14836?logo=gmail&amp;logoColor=white" alt="Email" /></a>
  <a href="https://botsec.dev"><img src="https://badges.botsec.dev/badge/Website-58a6ff?logo=googlechrome&amp;logoColor=white" alt="Website" /></a>
</p>

<br />

<img src="docs/screenshots/split.png" alt="MuGenAI v1 Split Workspace" width="900" />

</div>

---

## Overview

**MuGenAI** hosts `muse.ai` and [Gemini](https://gemini.google.com) side by side in a single, portable Windows desktop application built with **.NET 10**, **Avalonia UI 12**, and **Microsoft Edge WebView2**. Both services run on their official web surfaces inside isolated local profiles, wrapped in a unified frameless Zed-style GitHub Dark shell with custom Muse & Gemini tab icons, split compare view, collapsible live logs, background/tray sound & Windows toast notifications, system tray, in-page & global hotkeys, automatic WebView2 crash recovery, and fail-closed SHA-256 verified self-updates.

All application settings, browser profiles, downloads, and daily logs stay strictly inside a local `data/` directory next to `MuGenAI.exe` — zero installer required.

## Screenshots

| Muse Workspace | Gemini Workspace |
|---|---|
| ![Muse Workspace](docs/screenshots/muse.png) | ![Gemini Workspace](docs/screenshots/gemini.png) |

| Split Compare View | Collapsible Live Logs |
|---|---|
| ![Split Compare View](docs/screenshots/split.png) | ![Collapsible Live Logs](docs/screenshots/live-logs.png) |

## Highlights

- **Two AI workspaces, one unified header** — Switch instantly between **Muse** (`Ctrl+1`), **Gemini** (`Ctrl+2`), or **Split Compare** (`Ctrl+3`) with custom brand SVG icons, lazy-initialized WebView2 instances, Win32 subclassed bounds sync, and compact icon-only controls in the top bar (no bulky footer). All shortcuts (`Ctrl+1/2/3`, `Ctrl+R`, `Ctrl+L`, `Ctrl+Q`) work seamlessly even when focus is inside the chat prompt.
- **100% portable single-file** — Sessions, settings, window state, downloads, and logs reside strictly under `data/` beside `MuGenAI.exe`. Move the folder anywhere and keep your sign-ins.
- **Isolated profiles & strict security boundaries** — Separate WebView2 user-data folders (`data/profiles/muse` and `data/profiles/gemini`), in-app `AuthPopupWindow` for Google/Muse OAuth (including path-scoped Google cookie-propagation routes and fail-closed media denial), explicit session-only confirmation modal for camera/microphone on exact service hosts, fail-closed URI scheme filtering (`mailto:`/`tel:` only), and default-browser routing for external links.
- **Resilient & low-overhead WebView2 runtime** — Automatic startup detection for missing Microsoft Edge WebView2 Runtime with a guided Evergreen Bootstrapper download & Retry panel, crash-loop-safe recovery if a WebView2 process exits, zero foreground DOM polling overhead during Gemini Thinking/streaming, and safe anti-throttling flags.
- **Zed-style GitHub Dark UX** — Frameless custom titlebar, embedded `IoskeleyMono` typeface, `Hugeicons` SVG icons with semantic colors (red Clear Session & Clear Logs), centered button typography, in-app header toasts, collapsible **Live Logs** drawer (`Ctrl+L`) with active URL bar and automatic token redaction, and custom confirmation modals.
- **Background & tray sound + Windows toast notifications** — Zero-dependency Win32 audio chimes paired with clickable **Windows Toast Notifications** (Notification Center) that fire **only** when MuGenAI is behind another active window, minimized, or hidden in the system tray; clicking a toast focuses MuGenAI and activates the related service tab. Both sound and toast alerts are independently toggleable in the About modal.
- **Desktop productivity & verified updates** — Single-instance mutex + Named Pipe IPC focus, multi-monitor window & maximize restoration, safe system tray minimize/restore, global hotkey (`Ctrl+Alt+M`), `Ctrl+Q` quick exit, and fail-closed SHA-256 **Update & Restart** self-updater via `aozora-kenzu/MuGenAI` GitHub Releases.

## Supported Capabilities

| Capability | Muse | Gemini |
|---|---|---|
| Official web feature set (WebView2) | Yes | Yes |
| Isolated portable login profile | Yes | Yes |
| In-app OAuth sign-in & cookie propagation | Yes | Yes |
| Explicit camera/microphone approval (exact host) | Yes | Yes |
| Sanitized downloads to `data/downloads/` | Yes | Yes |
| Background / tray sound & Windows toast alerts | Yes | Yes |
| In-page keyboard shortcuts (`Ctrl+1/2/3/R/L/Q`) | Yes | Yes |
| Automatic WebView2 crash recovery | Yes | Yes |
| Per-service zoom & session reset | Yes | Yes |
| Side-by-side Split compare view | Yes | Yes |

## Portable Setup & Directory Layout

Prerequisites: Windows 10 (1903+) / Windows 11 (x64) with Microsoft Edge WebView2 Runtime (preinstalled on Windows 11 and most Windows 10 systems; if missing, MuGenAI displays a built-in download prompt and Retry button).

Download `MuGenAI.exe` (or the portable `.zip`) from [GitHub Releases](https://github.com/aozora-kenzu/MuGenAI/releases), place it in any writable folder, and run `MuGenAI.exe`.

```text
MuGenAI/
|-- MuGenAI.exe
|-- MuGenAI.exe.sha256
`-- data/
    |-- settings.json
    |-- window-state.json
    |-- downloads/
    |-- logs/
    |-- updates/
    `-- profiles/
        |-- muse/
        `-- gemini/
```

## Build, Test & Publish from Source

Prerequisites: **.NET 10 SDK** on Windows x64.

```bat
build.bat --no-pause
```

`build.bat` runs `scripts/publish.ps1`, executes all unit tests, publishes the self-contained single-file `win-x64` binary into `dist\win-x64\`, strips `.pdb`/`.xml` artifacts, and writes `MuGenAI.exe.sha256`.

Manual commands:

```powershell
dotnet test MuGenAI.slnx -c Release --nologo
.\scripts\publish.ps1 -Configuration Release -Runtime win-x64
```

## Solution Architecture

```text
MuGenAI/
|-- build.bat
|-- MuGenAI.slnx
|-- Assets/
|   `-- appicon.png
|-- scripts/
|   |-- capture-screenshots.ps1
|   |-- generate-icon.ps1
|   `-- publish.ps1
|-- src/
|   |-- MuGenAI.Core/               # Portable paths, settings, service policy, shortcut mapper, sanitizer, LogHub, UpdateService
|   `-- MuGenAI.App/                # Avalonia 12 shell, WebView2Host, AuthPopupWindow, toast & desktop services, views
|-- tests/
|   `-- MuGenAI.Core.Tests/         # xUnit core test suite
|-- docs/
|   `-- screenshots/
`-- .github/
    `-- workflows/
        |-- ci.yml
        `-- release.yml
```

## Support & Links

- Developer: Aozora Kenzu
- Organization: AKZ Team
- Email: [aozora@botsec.dev](mailto:aozora@botsec.dev)
- Website: [botsec.dev](https://botsec.dev)
- Telegram: [@AozoraKZ](https://t.me/AozoraKZ)
- Repository: [github.com/aozora-kenzu/MuGenAI](https://github.com/aozora-kenzu/MuGenAI)

## License

MIT License (Copyright © 2026 Aozora Kenzu / AKZ Team). See [LICENSE](LICENSE).
