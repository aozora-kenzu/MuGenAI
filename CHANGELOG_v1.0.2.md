# MuGenAI v1.0.2 — 2026-12-17

WebView2 Performance settings in About, custom notification WAV, and audio fixes.

### Added
- **WebView2 Performance** section in the **About** modal (`AboutWindow`, `WebView2ArgumentsBuilder`, `AppSettings`) with persistent toggles for **Disable GPU VSync**, **GPU raster & zero-copy**, **Disable DirectComposition**, **Reduced motion** (`Emulation.setEmulatedMedia` `prefers-reduced-motion: reduce` via CDP), and **Sleep inactive tab** (`TrySuspendAsync` with automatic `Resume` on activation), plus a one-click **Restart App** button when startup browser flags change.
- Embedded custom notification sound asset (`Assets/mixkit-positive-notification-951.wav`) in `SoundNotificationService` with fallback to synthesized chimes.

### Fixed
- Prevented DevTools windows owned by WebView2 child processes (`BrowserHostManager.OwnsProcessId`) from being misclassified as external foreground apps when checking background/tray notification or observer state.
- Disabled process EcoQoS / power and timer-resolution throttling at startup (`ProcessPerformanceHelper.DisablePowerThrottling`) to reduce frame-pacing stalls on Windows 11.
