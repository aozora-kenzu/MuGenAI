# MuGenAI v1.1.5 — 2026-12-26

Fix Grok login redirect by allowlisting xAI/Grok auth subdomains.

### Fixed
- **Grok In-App Sign-In Redirect (`ServiceCatalog`, `ServicePolicyHelper`)** — Added `auth.grokusercontent.com`, `login.x.ai`, and `auth.spacexsi.com` to `ServiceCatalog.Grok.AllowedAuthHosts` so Email (xAI) and Google sign-in flows stay inside the app instead of being bounced to the external default browser, while keeping non-auth UGC subdomains (`assets.grokusercontent.com`), external links (`x.ai/legal`, `docs.x.ai`), and third-party SSO domains (`x.com`, `appleid.apple.com`, `github.com`) fail-closed to the default browser and restricting camera/microphone prompts to exact hosts (`grok.com`, `www.grok.com`).
- **Grok Auth Policy Tests (`Stage2PolicyAndDownloadTests`)** — Added unit test coverage verifying in-app auth handling for `auth.grokusercontent.com`, `login.x.ai`, and `auth.spacexsi.com`, external-browser fallback for `assets.grokusercontent.com`, and media permission denial on `auth.grokusercontent.com`.
