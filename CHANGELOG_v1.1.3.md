# MuGenAI v1.1.3 — 2026-12-26

ChatGPT multi-account support (Email + Google login) and dynamic icons.

### Added
- **ChatGPT Multi-Account Service (`ServiceCatalog`, `ProfileStore`, `AppSettings`, `PortablePaths`)** — Added `ServiceId.ChatGpt` (`https://chatgpt.com`, profile folder `chatgpt`, accent `#3fb950`, persisted `ZoomChatGpt`) with default `chatgpt-default` profile seeding on fresh installs and full isolated multi-account / Split Workspace support (`ChatGPT + Gemini`, `ChatGPT + Muse`, or multiple ChatGPT accounts).
- **Email + Google Login Policy (`ServiceCatalog`, `ServicePolicyHelper`, `WebView2Host`)** — Allowlisted OpenAI Email and Google OAuth hosts (`chatgpt.com`, `chat.openai.com`, `auth.openai.com`, `auth0.openai.com`, `login.openai.com`, `accounts.google.com`) for in-app sign-in while keeping external OpenAI/third-party domains fail-closed to the default Windows browser and restricting camera/microphone prompts to exact hosts (`chatgpt.com`, `www.chatgpt.com`).
- **ChatGPT Brand Vector & Dynamic Taskbar/Toast Icons (`chatgpt.svg`, `ProfileIconGenerator`, `TaskbarIdentityHelper`)** — Embedded the ChatGPT SVG brand icon (`#10a37f`) and added GDI+ logo rendering for separate Windows Taskbar `.ico` icons (single and Split Workspace) and dynamic badge-ring Windows Toast PNG logos (`toast-chatgpt-<hex>.png`).
- **Launcher, Profile Editor & Tray Integration (`LauncherWindow`, `LauncherViewModel`, `ProfileEditorWindow`, `WorkspaceWindow`, `TrayIconService`)** — Added the `ChatGPT` filter tab, `+ ChatGPT` quick-add button, ChatGPT service selector in Profile Editor, Split Workspace pairing, and ChatGPT tray/toast labeling.

### Changed
- **Documentation & Disclaimers (`README.md`, `AGENTS.md`, `AboutWindow`, `MainViewModel`)** — Added unofficial application disclaimers covering Muse AI / Meta, Gemini / Google, and ChatGPT / OpenAI, and updated app metadata, About subtitle, and documentation for 3-service support.
