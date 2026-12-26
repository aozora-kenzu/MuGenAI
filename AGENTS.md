# MuGenAI — Project Rules

Mengikuti seluruh aturan global `AGENTS.md` induk untuk aplikasi desktop portable, dengan pengecualian dan spesifikasi berikut:

- **Repository:** `aozora-kenzu/MuGenAI` (GitHub Releases untuk verifikasi `.sha256` & self-updater).
- **Pengecualian WebView2:** Aplikasi ini secara eksplisit menggunakan **Microsoft Edge WebView2** (tanpa CEF) untuk memuat `muse.ai`, `gemini.google.com`, `chatgpt.com`, dan `grok.com` dalam profil terisolasi.
- **Target Build:** `.NET 10`, `Avalonia UI 12`, portable single-file `win-x64` (`dist\win-x64\MuGenAI.exe` + `.sha256`), berjalan dengan `level="asInvoker"` (tanpa hak administrator/UAC).
- **Portabilitas 100%:** Seluruh state, konfigurasi, log, profil browser, ikon dinamis, update, dan unduhan disimpan di folder `data\` sejajar dengan `MuGenAI.exe`. Tidak menulis ke Registry atau `%AppData%`.
- **Tipografi & Ikon (Embedded `AvaloniaResource`):**
  - Font utama: `IoskeleyMono` dari `src/MuGenAI.App/Assets/Fonts/` (tanpa hardcode path lokal dev).
  - Ikon vektor: Hugeicons SVG dari `src/MuGenAI.App/Assets/Icons/` dengan pewarnaan semantik (mis. merah untuk aksi hapus/bersihkan sesi & log) + ikon brand `muse.svg`, `gemini.svg`, `chatgpt.svg`, & `grok.svg`.
- **Standar UX Desktop (v1.1.x Multi-Account):**
  - Single-instance mutex lock + Named Pipe IPC (mendukung `--launcher`, `--profile <id>`, `--split <id1>,<id2>` dan klik Windows Toast; mutex dilepas di UI thread hanya setelah proses pengganti/updater berhasil diluncurkan).
  - Simpan & pulihkan posisi, ukuran, dan status maximize window saat restart (`data/window-state.json` dengan validasi monitor aktif).
  - **MuGenAI Launcher** multi-akun dengan kartu drag-to-reorder, filter `All`/`Muse`/`Gemini`/`ChatGPT`/`Grok`, quick-add, status `Running`/`Idle`, serta **WorkspaceWindow** terpisah per akun atau **Split Workspace** bebas dua akun dengan unified header bergaya Zed (tanpa footer) dan ikon taskbar ring berwarna dinamis (`AppUserModelID`).
  - Panel Live Log collapsible di bagian bawah dengan redaksi token otomatis.
  - Pengaturan persisten `ForceSmoothAnimations` (default `true`, *mutually exclusive* dengan `ReducedMotion`) melalui CDP `Emulation.setEmulatedMedia` saat inisialisasi, selesai navigasi, dan perubahan toggle.
  - Notifikasi suara zero-dependency & Windows Toast Notifications (`CommunityToolkit.WinUI.Notifications`, fallback aman ke suara) per-window khusus saat akun berada di background atau System Tray.
  - Deteksi WebView2 Runtime hilang (kartu unduh Evergreen Bootstrapper + Retry), pemulihan otomatis `ProcessFailed` via `WebView2RecoveryPolicy` dengan rate limit, dan penerusan shortcut `Ctrl+1/2/3/R/L/Q` lewat `AcceleratorKeyPressed`.
  - Persetujuan eksplisit kamera/mikrofon pada exact host layanan + fail-closed di OAuth popup; allowlist path OAuth Google; skema URI eksternal dibatasi `mailto:`/`tel:`; navigasi eksternal dibuka di browser default.
  - Modal About format key-value (`Version`, `Developer`, `Organization`, `Email`, `Website`, `Telegram`, `GitHub`, `License`, `Stack`, `App Folder`, `Data Folder`) tanpa underline, plus tombol `GitHub Profile` dan `Telegram`.
  - Auto-updater GitHub Releases fail-closed berbasis `.sha256` dengan verifikasi ulang hash `certutil` sebelum backup dan sesudah move dalam alur **Update & Restart**.
