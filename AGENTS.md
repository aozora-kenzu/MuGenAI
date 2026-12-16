# MuGenAI — Project Rules

Mengikuti seluruh aturan global `C:\EnvStackUI\www\apps_build\AGENTS.md`, dengan pengecualian dan spesifikasi berikut:

- **Repository:** `aozora-kenzu/MuGenAI` (GitHub Releases untuk verifikasi `.sha256` & self-updater).
- **Pengecualian WebView2:** Aplikasi ini secara eksplisit menggunakan **Microsoft Edge WebView2** (tanpa CEF) untuk memuat `muse.ai` dan `gemini.google.com` dalam profil terisolasi.
- **Target Build:** `.NET 10`, `Avalonia UI 12`, portable single-file `win-x64` (`dist\win-x64\MuGenAI.exe` + `.sha256`).
- **Portabilitas 100%:** Seluruh state, konfigurasi, log, profil browser, dan unduhan disimpan di folder `data\` sejajar dengan `MuGenAI.exe`. Tidak menulis ke Registry atau `%AppData%`.
- **Tipografi & Ikon:**
  - Font utama: `IoskeleyMono` dari `D:\Fonts\IoskeleyMono\IoskeleyMono\Normal\Hinted`.
  - Ikon vektor: `D:\icons\hugeicons\icons` dengan pewarnaan semantik (mis. merah untuk aksi hapus/bersihkan sesi & log) + ikon brand `muse.svg` & `gemini.svg`.
- **Standar UX Desktop:**
  - Single-instance mutex lock + Named Pipe IPC (fokuskan window aktif jika dibuka ulang).
  - Simpan & pulihkan posisi, ukuran, dan status maximize window saat restart.
  - Unified header bergaya Zed (tab `Muse`, `Gemini`, `Split`, kontrol navigasi/zoom/Downloads/Clear Session/Live Logs/About tanpa footer).
  - Panel Live Log collapsible di bagian bawah dengan redaksi token otomatis.
  - Notifikasi suara zero-dependency & Windows Toast Notifications (`CommunityToolkit.WinUI.Notifications`, fallback aman ke suara) khusus saat aplikasi berada di background atau System Tray.
  - Deteksi WebView2 Runtime hilang (kartu unduh Evergreen Bootstrapper + Retry), pemulihan otomatis `ProcessFailed`, dan penerusan shortcut `Ctrl+1/2/3/R/L/Q` lewat `AcceleratorKeyPressed`.
  - Persetujuan eksplisit kamera/mikrofon pada exact host layanan + fail-closed di OAuth popup; allowlist path OAuth Google; skema URI eksternal dibatasi `mailto:`/`tel:`; navigasi eksternal dibuka di browser default.
  - Modal About format key-value (`Version`, `Developer`, `Organization`, `Email`, `Website`, `Telegram`, `GitHub`, `License`, `Stack`, `App Folder`, `Data Folder`) tanpa underline.
  - Auto-updater GitHub Releases fail-closed berbasis `.sha256` dengan alur **Update & Restart**.
