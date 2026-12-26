# MuGenAI v1.1.4 — 2026-12-26

Grok multi-account support (Email xAI + Google login) and dynamic icons.

### Added
- **Grok Multi-Account Service (`ServiceCatalog`, `ProfileStore`, `AppSettings`, `PortablePaths`)** — Added `ServiceId.Grok` (`https://grok.com`, profile folder `grok`, accent `#d29922`, persisted `ZoomGrok`) with default `grok-default` profile seeding on fresh installs and full isolated multi-account / Split Workspace support (`Grok + ChatGPT`, `Grok + Gemini`, `Grok + Muse`, or multiple Grok accounts).
- **Email (xAI) + Google Login Policy (`ServiceCatalog`, `ServicePolicyHelper`)** — Allowlisted xAI Email and Google OAuth hosts (`grok.com`, `accounts.x.ai`, `auth.x.ai`, `accounts.spacexsi.com`, `accounts.google.com`) for in-app sign-in while keeping external and third-party SSO domains (`x.com`, `api.twitter.com`, `appleid.apple.com`, `docs.x.ai`, etc.) fail-closed to the default Windows browser and restricting camera/microphone prompts to exact hosts (`grok.com`, `www.grok.com`).
- **Grok Brand Vector & Dynamic Taskbar/Toast Icons (`grok.svg`, `ProfileIconGenerator`, `TaskbarIdentityHelper`)** — Embedded the Grok SVG brand icon (`#e6edf3`) and added GDI+ logo rendering for separate Windows Taskbar `.ico` icons (single and Split Workspace) and dynamic badge-ring Windows Toast PNG logos (`toast-grok-<hex>.png`).
- **Launcher, Profile Editor & Tray Integration (`LauncherWindow`, `LauncherViewModel`, `ProfileEditorWindow`, `TrayIconService`)** — Added the `Grok` filter tab, `+ Grok` quick-add button, Grok service selector in Profile Editor, Split Workspace pairing, and Grok tray/toast labeling.

### Changed
- **Documentation & Disclaimers (`README.md`, `AGENTS.md`, `MainViewModel`, `MuGenAI.App.csproj`)** — Updated app metadata, About subtitle, unofficial application disclaimers (adding Grok / xAI), and documentation for 4-service support (`Muse`, `Gemini`, `ChatGPT`, `Grok`).
