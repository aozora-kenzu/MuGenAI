using System.Collections.Specialized;
using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using MuGenAI.App.Browser;
using MuGenAI.App.Services;
using MuGenAI.App.ViewModels;
using MuGenAI.Core.Models;

namespace MuGenAI.App.Views;

// Jendela utama MuGenAI bergaya Zed.dev (GitHub Dark + IoskeleyMono), menghubungkan BrowserHostManager,
// WindowStateService, TrayIconService, GlobalHotkeyService, dan modal kustom.
public sealed partial class MainWindow : Window
{
    private readonly MainViewModel _vm;
    private readonly BrowserHostManager _hostManager;
    private readonly WindowStateService _windowStateService;
    private readonly TrayIconService _trayService;
    private readonly SoundNotificationService _soundService;
    private readonly WindowsToastService _toastService;
    private GlobalHotkeyService? _hotkeyService;

    private bool _exiting;
    private bool _cleanedUp;

    public MainWindow(
        MainViewModel viewModel,
        BrowserHostManager hostManager,
        WindowStateService windowStateService,
        TrayIconService trayService)
    {
        _vm = viewModel;
        _hostManager = hostManager;
        _windowStateService = windowStateService;
        _trayService = trayService;
        _soundService = new SoundNotificationService(_vm.LogHub);
        _toastService = new WindowsToastService(_vm.Paths, _vm.LogHub);

        DataContext = viewModel;
        InitializeComponent();

        MuseContainer.Child = _hostManager.GetHost(ServiceId.Muse).View;
        GeminiContainer.Child = _hostManager.GetHost(ServiceId.Gemini).View;

        _hostManager.HostUrlChanged += OnHostUrlChanged;
        _hostManager.HostStatusChanged += OnHostStatusChanged;
        _hostManager.HostDownloadCompleted += OnHostDownloadCompleted;
        _hostManager.HostNotificationRequested += OnHostNotificationRequested;
        _hostManager.HostShortcutPressed += OnHostShortcutPressed;
        _hostManager.HostRuntimeMissing += OnHostRuntimeMissing;
        _vm.LiveLogs.CollectionChanged += OnLiveLogsCollectionChanged;

        _vm.ReducedMotionChangedHandler = enabled => _hostManager.ApplyAllReducedMotion(enabled);
        _vm.SleepInactiveTabChangedHandler = enabled => _hostManager.SetAllSleepWhenHidden(enabled);
        _vm.RestartAppHandler = RestartApplication;

        _windowStateService.AttachAndRestore(this);

        _trayService.Register(
            onToggleVisibility: () => Dispatcher.UIThread.Post(ToggleVisibility),
            onShowWindow: ShowFromTray,
            onOpenService: serviceId => Dispatcher.UIThread.Post(() =>
            {
                ShowFromTray();
                _ = SelectServiceAsync(serviceId);
            }),
            onExit: RequestExit);

        _toastService.Register(targetService => Dispatcher.UIThread.Post(() =>
        {
            ShowFromTray();
            if (targetService.HasValue)
                _ = SelectServiceAsync(targetService.Value);
        }));

        RefreshTabAndLayoutVisuals();

        Opened += OnWindowOpened;
        Closing += OnWindowClosing;
        Closed += OnWindowClosed;
        Activated += (_, _) => UpdateBackgroundMonitoring();
        Deactivated += (_, _) => Dispatcher.UIThread.Post(UpdateBackgroundMonitoring, DispatcherPriority.Background);
        KeyDown += OnWindowKeyDown;
        Resized += (_, _) => _hostManager.RefreshAllBounds();
        PositionChanged += (_, _) => _hostManager.NotifyAllWindowMoved();
        PropertyChanged += OnWindowPropertyChanged;
    }

    private IBrowserHost ActiveHost => _hostManager.GetHost(_vm.ActiveService);

    public void ShowFromTray()
    {
        Dispatcher.UIThread.Post(() =>
        {
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();
        });
    }

    // Dipanggil oleh SingleInstanceService saat pengguna membuka MuGenAI.exe untuk kedua kalinya atau lewat klik toast.
    public void FocusFromSecondInstance(ServiceId? targetService = null)
    {
        Dispatcher.UIThread.Post(() =>
        {
            Show();
            if (WindowState == WindowState.Minimized)
                WindowState = WindowState.Normal;
            Activate();

            if (targetService.HasValue)
            {
                _ = SelectServiceAsync(targetService.Value);
                return;
            }

            _vm.ShowToast("MuGenAI is already running — focused active window.", ToastLevel.Info);
            _vm.LogHub.Info("Second instance launch detected; focused active window.");
        });
    }

    public void RequestExit()
    {
        Dispatcher.UIThread.Post(() =>
        {
            _exiting = true;
            Close();
        });
    }

    private void RestartApplication()
    {
        Dispatcher.UIThread.Post(() =>
        {
            var exePath = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exePath) ||
                !exePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
                Path.GetFileName(exePath).Equals("dotnet.exe", StringComparison.OrdinalIgnoreCase))
            {
                _vm.ShowToast("Please restart MuGenAI manually to apply WebView2 flags.", ToastLevel.Info);
                return;
            }

            try
            {
                _windowStateService.Save(this);
                _vm.SaveSettings();
                Program.SingleInstance?.ReleaseForRestart();

                Process.Start(new ProcessStartInfo(exePath)
                {
                    WorkingDirectory = _vm.Paths.BaseDirectory,
                    UseShellExecute = true
                });

                _vm.LogHub.Info("Restarting MuGenAI to apply WebView2 performance settings...");
                _exiting = true;
                Close();
            }
            catch (Exception ex)
            {
                _vm.LogHub.Error($"Failed to restart MuGenAI: {ex.Message}");
                _vm.ShowToast($"Could not restart automatically: {ex.Message}", ToastLevel.Error);
            }
        });
    }

    private async void OnWindowOpened(object? sender, EventArgs e)
    {
        if (_vm.Settings.EnableGlobalHotkey)
        {
            _hotkeyService = new GlobalHotkeyService(
                this,
                () => Dispatcher.UIThread.Post(ToggleVisibility),
                _vm.LogHub);
            _hotkeyService.Register(_vm.Settings.GlobalHotkeyGesture);
        }

        if (!WebView2RuntimeHelper.IsRuntimeInstalled(out var runtimeVersion))
        {
            ShowWebView2MissingState("Microsoft Edge WebView2 Runtime was not found on this Windows PC. Install the official Evergreen Bootstrapper from Microsoft, then click Retry.");
        }
        else
        {
            _vm.IsWebView2Missing = false;
            _vm.LogHub.Info($"Detected Microsoft Edge WebView2 Runtime v{runtimeVersion}.");
            await ActivateConfiguredBrowserAsync();
        }

        if (_vm.Settings.StartMinimized && _trayService.IsRegistered)
            Hide();

        UpdateBackgroundMonitoring();
    }

    private async Task ActivateConfiguredBrowserAsync()
    {
        if (_vm.IsSplitView)
            await _hostManager.ActivateSplitAsync();
        else
            await _hostManager.ActivateAsync(_vm.ActiveService);

        _vm.CurrentUrl = ActiveHost.CurrentUrl;
    }

    private void ShowWebView2MissingState(string message)
    {
        _vm.WebView2MissingMessage = message;
        _vm.IsWebView2Missing = true;
        _vm.StatusText = "Microsoft Edge WebView2 Runtime is not installed.";
        _vm.LogHub.Warn(message);
        _vm.ShowToast("WebView2 Runtime is missing — click Download to install.", ToastLevel.Warning, 6000);
    }

    private void OnWindowClosing(object? sender, WindowClosingEventArgs e)
    {
        _windowStateService.Save(this);

        if (!_exiting && _vm.CloseToTray && _trayService.IsRegistered)
        {
            e.Cancel = true;
            Hide();
            _vm.LogHub.Info("Main window hidden to system tray.");
            return;
        }

        CleanupResources();
    }

    private void OnWindowClosed(object? sender, EventArgs e)
    {
        _windowStateService.Save(this);
        CleanupResources();
    }

    private void CleanupResources()
    {
        if (_cleanedUp)
            return;

        _cleanedUp = true;

        _hostManager.HostUrlChanged -= OnHostUrlChanged;
        _hostManager.HostStatusChanged -= OnHostStatusChanged;
        _hostManager.HostDownloadCompleted -= OnHostDownloadCompleted;
        _hostManager.HostNotificationRequested -= OnHostNotificationRequested;
        _hostManager.HostShortcutPressed -= OnHostShortcutPressed;
        _hostManager.HostRuntimeMissing -= OnHostRuntimeMissing;
        _vm.LiveLogs.CollectionChanged -= OnLiveLogsCollectionChanged;

        _hotkeyService?.Dispose();
        _hotkeyService = null;

        _toastService.Dispose();
        _soundService.Dispose();
        _trayService.Dispose();
        _hostManager.Dispose();
        _vm.Dispose();
    }

    private async Task SelectServiceAsync(ServiceId serviceId)
    {
        _vm.IsSplitView = false;
        _vm.ActiveService = serviceId;
        RefreshTabAndLayoutVisuals();

        var host = _hostManager.GetHost(serviceId);
        _vm.CurrentUrl = host.CurrentUrl;
        _vm.StatusText = $"{host.Service.DisplayName} active.";
        await _hostManager.ActivateAsync(serviceId);
    }

    private async Task ToggleSplitAsync()
    {
        _vm.IsSplitView = !_vm.IsSplitView;
        RefreshTabAndLayoutVisuals();

        if (_vm.IsSplitView)
        {
            _vm.StatusText = "Split view active (Muse + Gemini).";
            await _hostManager.ActivateSplitAsync();
        }
        else
        {
            _vm.CurrentUrl = ActiveHost.CurrentUrl;
            _vm.StatusText = $"{ActiveHost.Service.DisplayName} active.";
        }
    }

    private void RefreshTabAndLayoutVisuals()
    {
        var museHost = _hostManager.GetHost(ServiceId.Muse);
        var geminiHost = _hostManager.GetHost(ServiceId.Gemini);

        if (_vm.IsSplitView)
        {
            BrowserGrid.ColumnDefinitions = new ColumnDefinitions("*,*");
            museHost.SetHostVisible(true);
            geminiHost.SetHostVisible(true);
        }
        else if (_vm.ActiveService == ServiceId.Muse)
        {
            BrowserGrid.ColumnDefinitions = new ColumnDefinitions("*,0");
            museHost.SetHostVisible(true);
            geminiHost.SetHostVisible(false);
        }
        else
        {
            BrowserGrid.ColumnDefinitions = new ColumnDefinitions("0,*");
            museHost.SetHostVisible(false);
            geminiHost.SetHostVisible(true);
        }

        MuseTabButton.Classes.Set("active", _vm.IsMuseTabActive);
        GeminiTabButton.Classes.Set("active", _vm.IsGeminiTabActive);
        SplitButton.Classes.Set("active", _vm.IsSplitView);
        SplitButtonLabel.Text = _vm.IsSplitView ? "Split: On" : "Split";
        LiveLogsToggleButton.Classes.Set("active", _vm.IsLiveLogsVisible);

        // Sinkronkan ulang ukuran WebView2 segera setelah perubahan kolom/layout selesai diterapkan.
        _hostManager.RefreshAllBounds();
    }

    private void OnWindowPropertyChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (e.Property == WindowStateProperty)
        {
            _hostManager.RefreshAllBounds();
            UpdateBackgroundMonitoring();
        }
        else if (e.Property == IsVisibleProperty)
        {
            UpdateBackgroundMonitoring();
        }
    }

    private void UpdateBackgroundMonitoring()
    {
        if (_cleanedUp)
            return;

        var isBackground = SoundNotificationService.IsApplicationInBackgroundOrTray(this, _hostManager.OwnsProcessId);
        _hostManager.SetAllBackgroundMonitoring(isBackground);
    }

    private void ToggleMaximize() =>
        WindowState = WindowState == WindowState.Maximized
            ? WindowState.Normal
            : WindowState.Maximized;

    private void ToggleVisibility()
    {
        if (IsVisible && WindowState != WindowState.Minimized)
            Hide();
        else
            ShowFromTray();
    }

    private void OnHostUrlChanged(object? sender, (ServiceId ServiceId, string Url) args)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (args.ServiceId == _vm.ActiveService)
                _vm.CurrentUrl = args.Url;
        });
    }

    private void OnHostStatusChanged(object? sender, (ServiceId ServiceId, string Message) args)
    {
        Dispatcher.UIThread.Post(() =>
        {
            if (_vm.IsSplitView || args.ServiceId == _vm.ActiveService)
                _vm.StatusText = args.Message;
        });
    }

    private void OnHostDownloadCompleted(object? sender, (ServiceId ServiceId, string Message) args)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _vm.StatusText = args.Message;
            _vm.ShowToast(args.Message, ToastLevel.Success);
        });
    }

    private void OnHostNotificationRequested(
        object? sender,
        (ServiceId ServiceId, NotificationSoundKind Kind, string Reason) args)
    {
        Dispatcher.UIThread.Post(() =>
        {
            _soundService.NotifyIfBackground(
                this,
                _vm.EnableSoundNotifications,
                args.Kind,
                $"[{args.ServiceId}] {args.Reason}",
                _hostManager.OwnsProcessId);

            _toastService.NotifyIfBackground(
                this,
                _vm.EnableToastNotifications,
                args.ServiceId,
                args.Kind,
                args.Reason,
                _hostManager.OwnsProcessId);
        });
    }

    private void OnHostShortcutPressed(object? sender, AppShortcutAction action)
    {
        Dispatcher.UIThread.Post(() => HandleShortcutAction(action));
    }

    private void OnHostRuntimeMissing(object? sender, string message)
    {
        Dispatcher.UIThread.Post(() => ShowWebView2MissingState(message));
    }

    private void OnLiveLogsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (!_vm.IsLiveLogsVisible)
            return;

        Dispatcher.UIThread.Post(() => LiveLogsScrollViewer.ScrollToEnd(), DispatcherPriority.Background);
    }

    private void OnWindowKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.KeyModifiers != KeyModifiers.Control)
            return;

        AppShortcutAction? action = e.Key switch
        {
            Key.D1 => AppShortcutAction.SelectMuse,
            Key.D2 => AppShortcutAction.SelectGemini,
            Key.D3 => AppShortcutAction.ToggleSplit,
            Key.R => AppShortcutAction.Reload,
            Key.L => AppShortcutAction.ToggleLiveLogs,
            Key.Q => AppShortcutAction.Exit,
            _ => null
        };

        if (action.HasValue)
        {
            HandleShortcutAction(action.Value);
            e.Handled = true;
        }
    }

    private void HandleShortcutAction(AppShortcutAction action)
    {
        switch (action)
        {
            case AppShortcutAction.SelectMuse:
                _ = SelectServiceAsync(ServiceId.Muse);
                break;
            case AppShortcutAction.SelectGemini:
                _ = SelectServiceAsync(ServiceId.Gemini);
                break;
            case AppShortcutAction.ToggleSplit:
                _ = ToggleSplitAsync();
                break;
            case AppShortcutAction.Reload:
                ActiveHost.Reload();
                break;
            case AppShortcutAction.ToggleLiveLogs:
                ToggleLiveLogs();
                break;
            case AppShortcutAction.Exit:
                RequestExit();
                break;
        }
    }

    private void ToggleLiveLogs()
    {
        _vm.IsLiveLogsVisible = !_vm.IsLiveLogsVisible;
        LiveLogsToggleButton.Classes.Set("active", _vm.IsLiveLogsVisible);
        if (_vm.IsLiveLogsVisible)
            Dispatcher.UIThread.Post(() => LiveLogsScrollViewer.ScrollToEnd(), DispatcherPriority.Background);
        _hostManager.RefreshAllBounds();
    }

    private void OnHeaderPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        if (IsInteractiveSource(e.Source as Visual))
            return;

        if (e.ClickCount == 2)
        {
            ToggleMaximize();
            return;
        }

        BeginMoveDrag(e);
    }

    private static bool IsInteractiveSource(Visual? source)
    {
        for (var current = source; current is not null; current = current.GetVisualParent())
        {
            if (current is Button or TextBox or ToggleButton or CheckBox or ComboBox)
                return true;
        }
        return false;
    }

    // --- XAML Event Handlers ---

    private void OnMuseTabClick(object? sender, RoutedEventArgs e) => _ = SelectServiceAsync(ServiceId.Muse);
    private void OnGeminiTabClick(object? sender, RoutedEventArgs e) => _ = SelectServiceAsync(ServiceId.Gemini);
    private void OnSplitClick(object? sender, RoutedEventArgs e) => _ = ToggleSplitAsync();
    private void OnToggleLiveLogsClick(object? sender, RoutedEventArgs e) => ToggleLiveLogs();

    private async void OnAboutClick(object? sender, RoutedEventArgs e)
    {
        var about = new AboutWindow(_vm);
        await about.ShowDialog(this);
    }

    private void OnMinimizeClick(object? sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;
    private void OnMaximizeClick(object? sender, RoutedEventArgs e) => ToggleMaximize();
    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    private void OnBackClick(object? sender, RoutedEventArgs e) => ActiveHost.GoBack();
    private void OnForwardClick(object? sender, RoutedEventArgs e) => ActiveHost.GoForward();
    private void OnReloadClick(object? sender, RoutedEventArgs e) => ActiveHost.Reload();
    private void OnHomeClick(object? sender, RoutedEventArgs e) => ActiveHost.NavigateHome();

    private void OnZoomOutClick(object? sender, RoutedEventArgs e) =>
        ActiveHost.SetZoom(_vm.AdjustActiveZoom(-0.1));

    private void OnZoomInClick(object? sender, RoutedEventArgs e) =>
        ActiveHost.SetZoom(_vm.AdjustActiveZoom(0.1));

    private void OnDownloadsClick(object? sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(_vm.Paths.DownloadsDirectory);
            Process.Start(new ProcessStartInfo
            {
                FileName = _vm.Paths.DownloadsDirectory,
                UseShellExecute = true
            });
        }
        catch (Exception ex)
        {
            _vm.ShowToast($"Could not open downloads folder: {ex.Message}", ToastLevel.Error);
            _vm.LogHub.Error($"Failed to open downloads folder: {ex.Message}");
        }
    }

    private async void OnClearSessionClick(object? sender, RoutedEventArgs e)
    {
        var serviceName = _vm.ActiveServiceDefinition.DisplayName;
        var dialog = new ConfirmDialogWindow(
            title: $"Clear {serviceName} Session?",
            message: $"This will clear cookies, cache, and site storage for {serviceName} and sign you out of this profile. Other services are not affected.",
            confirmLabel: "Clear Session");

        var confirmed = await dialog.ShowDialog<bool>(this);
        if (!confirmed)
            return;

        var cleared = await ActiveHost.ClearSessionAsync();
        _vm.ShowToast(
            cleared
                ? $"{serviceName} session cleared."
                : $"{serviceName} is not initialized yet.",
            cleared ? ToastLevel.Success : ToastLevel.Warning);
    }

    private async void OnCopyLogsClick(object? sender, RoutedEventArgs e)
    {
        var clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
        if (clipboard is null)
            return;

        var text = _vm.BuildLogsExportText();
        if (string.IsNullOrEmpty(text))
        {
            _vm.ShowToast("No logs to copy.", ToastLevel.Warning);
            return;
        }

        await clipboard.SetTextAsync(text);
        _vm.ShowToast("Copied live logs to clipboard.", ToastLevel.Success);
    }

    private void OnClearLogsClick(object? sender, RoutedEventArgs e)
    {
        _vm.ClearLogs();
        _vm.ShowToast("Live logs cleared.", ToastLevel.Info);
    }

    private void OnDownloadWebView2Click(object? sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(WebView2RuntimeHelper.EvergreenBootstrapperUrl)
            {
                UseShellExecute = true
            });
            _vm.LogHub.Info("Opened Microsoft Edge WebView2 Evergreen Bootstrapper download link.");
        }
        catch (Exception ex)
        {
            _vm.ShowToast($"Could not open WebView2 download link: {ex.Message}", ToastLevel.Error);
            _vm.LogHub.Error($"Failed to open WebView2 download link: {ex.Message}");
        }
    }

    private async void OnRetryWebView2Click(object? sender, RoutedEventArgs e)
    {
        if (!WebView2RuntimeHelper.IsRuntimeInstalled(out var runtimeVersion))
        {
            ShowWebView2MissingState("Microsoft Edge WebView2 Runtime is still not detected. Complete the Microsoft installer first, then click Retry.");
            return;
        }

        _vm.IsWebView2Missing = false;
        _vm.LogHub.Info($"Detected Microsoft Edge WebView2 Runtime v{runtimeVersion} after retry.");
        _vm.ShowToast($"WebView2 Runtime v{runtimeVersion} detected.", ToastLevel.Success);
        await ActivateConfiguredBrowserAsync();
        RefreshTabAndLayoutVisuals();
    }
}
