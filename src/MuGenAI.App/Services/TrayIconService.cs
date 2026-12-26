using Avalonia;
using Avalonia.Controls;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using MuGenAI.Core.Models;
using MuGenAI.Core.Services;

namespace MuGenAI.App.Services;

// Mengelola ikon system tray Avalonia dengan menu multi-akun yang selalu diperbarui dinamis.
// Jika pendaftaran gagal, IsRegistered tetap false agar CloseToTray tidak menyembunyikan jendela tanpa jalur keluar.
public sealed class TrayIconService : IDisposable
{
    private readonly LogHub? _logHub;
    private TrayIcon? _trayIcon;
    private Action? _onShowLauncher;
    private Action<string>? _onOpenProfile;
    private Action? _onExit;
    private bool _disposed;

    public TrayIconService(LogHub? logHub = null)
    {
        _logHub = logHub;
    }

    public bool IsRegistered { get; private set; }

    public bool Register(
        Action onToggleVisibility,
        Action onShowLauncher,
        Action<string> onOpenProfile,
        Action onExit,
        IReadOnlyList<AccountProfile> initialProfiles,
        IReadOnlySet<string> runningProfileIds)
    {
        if (_disposed || IsRegistered)
            return IsRegistered;

        if (Application.Current is not { } app)
            return false;

        _onShowLauncher = onShowLauncher;
        _onOpenProfile = onOpenProfile;
        _onExit = onExit;

        var trayIcon = new TrayIcon
        {
            ToolTipText = "MuGenAI Launcher - Multi-Account Muse, Gemini, ChatGPT & Grok",
            Menu = BuildMenu(initialProfiles, runningProfileIds),
            IsVisible = true
        };

        try
        {
            var iconUri = new Uri("avares://MuGenAI/Assets/appicon.png");
            if (AssetLoader.Exists(iconUri))
            {
                using var stream = AssetLoader.Open(iconUri);
                trayIcon.Icon = new WindowIcon(new Bitmap(stream));
            }
        }
        catch
        {
            // Ikon visual bersifat opsional; menu tray tetap berjalan.
        }

        trayIcon.Clicked += (_, _) => onToggleVisibility();

        try
        {
            TrayIcon.SetIcons(app, new TrayIcons { trayIcon });
            _trayIcon = trayIcon;
            IsRegistered = true;
            _logHub?.Info("System tray icon registered.");
            return true;
        }
        catch (Exception ex)
        {
            trayIcon.Dispose();
            IsRegistered = false;
            _logHub?.Warn($"System tray registration failed; close-to-tray disabled: {ex.Message}");
            return false;
        }
    }

    public void UpdateProfiles(IReadOnlyList<AccountProfile> profiles, IReadOnlySet<string> runningProfileIds)
    {
        if (_disposed || !IsRegistered || _trayIcon is null)
            return;

        try
        {
            _trayIcon.Menu = BuildMenu(profiles, runningProfileIds);
            var runningCount = runningProfileIds.Count;
            _trayIcon.ToolTipText = runningCount > 0
                ? $"MuGenAI Launcher ({runningCount} active)"
                : "MuGenAI Launcher - Multi-Account Muse, Gemini, ChatGPT & Grok";
        }
        catch (Exception ex)
        {
            _logHub?.Warn($"Could not refresh system tray menu: {ex.Message}");
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        IsRegistered = false;
        _onShowLauncher = null;
        _onOpenProfile = null;
        _onExit = null;

        if (_trayIcon is not null)
        {
            try
            {
                _trayIcon.IsVisible = false;
                if (Application.Current is { } app)
                    TrayIcon.SetIcons(app, null);
                _trayIcon.Dispose();
            }
            catch
            {
                // Jangan melempar exception saat proses shutdown
            }
            _trayIcon = null;
        }
    }

    private NativeMenu BuildMenu(IReadOnlyList<AccountProfile> profiles, IReadOnlySet<string> runningProfileIds)
    {
        var menu = new NativeMenu();

        var launcherItem = new NativeMenuItem("Open MuGenAI Launcher");
        launcherItem.Click += (_, _) => _onShowLauncher?.Invoke();
        menu.Items.Add(launcherItem);

        if (profiles.Count > 0)
        {
            menu.Items.Add(new NativeMenuItemSeparator());
            foreach (var profile in profiles)
            {
                var isRunning = runningProfileIds.Contains(profile.Id);
                var label = isRunning
                    ? $"● {profile.DisplayTitle} (Running)"
                    : $"Open {profile.DisplayTitle}";
                var item = new NativeMenuItem(label);
                var capturedId = profile.Id;
                item.Click += (_, _) => _onOpenProfile?.Invoke(capturedId);
                menu.Items.Add(item);
            }
        }

        menu.Items.Add(new NativeMenuItemSeparator());

        var exitItem = new NativeMenuItem("Exit MuGenAI");
        exitItem.Click += (_, _) => _onExit?.Invoke();
        menu.Items.Add(exitItem);

        return menu;
    }
}
