using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Web.WebView2.Core;
using MuGenAI.App.Services;
using MuGenAI.App.Views;
using MuGenAI.Core.Models;
using MuGenAI.Core.Services;

namespace MuGenAI.App.Browser;

// Host WebView2 portabel dengan lazy-init per tab, profil terisolasi (data/profiles/<service>),
// handler unduhan aman (data/downloads), persetujuan media eksplisit, navigasi eksternal ke browser default,
// dan pemantau aktivitas ringan untuk notifikasi suara saat background/tray.
public sealed class WebView2Host : NativeControlHost, IBrowserHost
{
    private const string ActivityObserverScript = """
        (() => {
            if (window.__mugenaiObserverInstalled) return;
            window.__mugenaiObserverInstalled = true;

            const postEvent = (type, reason) => {
                try {
                    if (window.chrome && window.chrome.webview) {
                        window.chrome.webview.postMessage(JSON.stringify({ type, reason }));
                    }
                } catch {}
            };

            // 1. Tangkap pemanggilan Web Notification standar dari situs.
            try {
                if (typeof window.Notification === 'function') {
                    const NativeNotification = window.Notification;
                    const WrappedNotification = function(title, options) {
                        postEvent('attention_required', 'web_notification');
                        return new NativeNotification(title, options);
                    };
                    WrappedNotification.prototype = NativeNotification.prototype;
                    Object.defineProperty(WrappedNotification, 'permission', {
                        get: () => NativeNotification.permission
                    });
                    WrappedNotification.requestPermission = (...args) =>
                        NativeNotification.requestPermission.apply(NativeNotification, args);
                    window.Notification = WrappedNotification;
                }
            } catch {}

            // 2. Pantau transisi status AI bekerja -> selesai serta kemunculan dialog persetujuan di halaman.
            // Timer polling HANYA aktif saat jendela MuGenAI benar-benar di background/tray (dikendalikan dari C#),
            // sehingga 0% timer dan 0% pemindaian DOM berjalan saat pengguna aktif melihat streaming di foreground.
            let busySince = 0;
            let idleSince = 0;
            let lastAttentionAt = 0;
            let bgTimer = null;
            const approvePattern = /^(allow|approve|confirm|grant|accept|permit|continue)$/i;
            const stopSelector = 'button[data-testid="stop-button"], button[aria-label*="Stop" i], button[aria-label*="Hentikan" i], button[aria-label*="Cancel generat" i], [role="button"][aria-label*="Stop" i], [role="button"][aria-label*="Hentikan" i]';

            const isVisible = (el) => {
                if (!el) return false;
                if (typeof el.checkVisibility === 'function') {
                    return el.checkVisibility();
                }
                return el.offsetParent !== null || window.getComputedStyle(el).position === 'fixed';
            };

            const isPageBusy = () => {
                const busyEl = document.querySelector('[aria-busy="true"]');
                if (busyEl && isVisible(busyEl)) return true;

                const stopBtn = document.querySelector(stopSelector);
                return isVisible(stopBtn);
            };

            const hasApprovalDialog = () => {
                const dialogs = document.querySelectorAll('[role="dialog"],[role="alertdialog"]');
                for (let d = 0; d < dialogs.length; d++) {
                    const dlg = dialogs[d];
                    const btns = dlg.querySelectorAll('button,[role="button"]');
                    let matched = false;
                    for (let b = 0; b < btns.length; b++) {
                        const text = (btns[b].textContent || btns[b].getAttribute('aria-label') || '').trim();
                        if (text.length > 0 && text.length <= 32 && approvePattern.test(text)) {
                            matched = true;
                            break;
                        }
                    }
                    if (matched && isVisible(dlg)) return true;
                }
                return false;
            };

            const tick = () => {
                try {
                    const now = Date.now();
                    if (isPageBusy()) {
                        if (busySince === 0) busySince = now;
                        idleSince = 0;
                    } else if (busySince > 0) {
                        if (idleSince === 0) {
                            idleSince = now;
                        } else if (now - idleSince >= 900) {
                            const busyDuration = idleSince - busySince;
                            busySince = 0;
                            idleSince = 0;
                            if (busyDuration >= 1200) {
                                postEvent('task_completed', 'response_finished');
                            }
                        }
                    }

                    if (hasApprovalDialog() && now - lastAttentionAt >= 6000) {
                        lastAttentionAt = now;
                        postEvent('attention_required', 'approval_prompt');
                    }
                } catch {}
            };

            window.__mugenaiSetBackgroundMode = (isBackground) => {
                if (isBackground) {
                    if (bgTimer === null) {
                        tick();
                        bgTimer = setInterval(tick, 1500);
                    }
                } else {
                    if (bgTimer !== null) {
                        clearInterval(bgTimer);
                        bgTimer = null;
                    }
                    busySince = 0;
                    idleSince = 0;
                }
            };
        })();
        """;

    private readonly string _profileDirectory;
    private readonly string _downloadsDirectory;
    private readonly LogHub? _logHub;
    private readonly AppSettings? _settings;
    private readonly SemaphoreSlim _initLock = new(1, 1);
    private readonly Dictionary<(string Host, CoreWebView2PermissionKind Kind), bool> _sessionMediaPermissions = new();
    private readonly Queue<DateTimeOffset> _recentAutoRecoveries = new();

    private CoreWebView2Environment? _environment;
    private CoreWebView2Controller? _controller;
    private NativeWindowHelper.HostWindowSubclass? _subclass;
    private CancellationTokenSource? _suspendCts;
    private IntPtr _hwnd;
    private double _zoomFactor;
    private bool _hostVisible = true;
    private bool _isBackgroundMonitoring;
    private bool _reducedMotion;
    private bool _forceSmoothAnimations;
    private bool _sleepWhenHidden;
    private bool _pendingInitialize;
    private int _disposed;

    private bool IsDisposed => Volatile.Read(ref _disposed) != 0;

    public WebView2Host(
        ServiceDefinition service,
        string profileDirectory,
        string downloadsDirectory,
        LogHub? logHub = null,
        double initialZoom = 1.0,
        AppSettings? settings = null)
    {
        Service = service;
        _profileDirectory = profileDirectory;
        _downloadsDirectory = downloadsDirectory;
        _logHub = logHub;
        _settings = settings;
        _zoomFactor = Math.Clamp(initialZoom, 0.5, 2.0);
        _reducedMotion = settings?.ReducedMotion ?? false;
        _forceSmoothAnimations = settings?.ForceSmoothAnimations ?? true;
        _sleepWhenHidden = settings?.SleepInactiveTab ?? false;
        CurrentUrl = service.HomeUrl;
    }

    public ServiceDefinition Service { get; }
    public Control View => this;
    public string CurrentUrl { get; private set; }
    public double ZoomFactor => _zoomFactor;
    public bool IsBrowserReady { get; private set; }
    public bool IsInitializing { get; private set; }
    public uint BrowserProcessId
    {
        get
        {
            try
            {
                return _controller?.CoreWebView2?.BrowserProcessId ?? 0;
            }
            catch
            {
                return 0;
            }
        }
    }

    public event EventHandler<string>? UrlChanged;
    public event EventHandler<string>? StatusChanged;
    public event EventHandler<string>? DownloadCompleted;
    public event EventHandler<(NotificationSoundKind Kind, string Reason)>? NotificationRequested;
    public event EventHandler<AppShortcutAction>? ShortcutPressed;
    public event EventHandler<string>? RuntimeMissing;

    protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
    {
        _hwnd = NativeWindowHelper.CreateChildHostWindow(parent.Handle);
        _subclass?.Dispose();
        _subclass = new NativeWindowHelper.HostWindowSubclass(_hwnd, SyncBounds);

        // Jika tab sudah diminta aktif sebelum HWND selesai dibuat, lanjutkan lazy-init sekarang.
        if (_pendingInitialize && !IsBrowserReady && !IsDisposed)
            Dispatcher.UIThread.Post(() => _ = EnsureInitializedAsync());

        return new PlatformHandle(_hwnd, "HWND");
    }

    protected override void DestroyNativeControlCore(IPlatformHandle control)
    {
        CloseController();
        _subclass?.Dispose();
        _subclass = null;
        NativeWindowHelper.SafeDestroyWindow(ref _hwnd);
    }

    protected override void OnSizeChanged(SizeChangedEventArgs e)
    {
        base.OnSizeChanged(e);
        RefreshBounds();
    }

    public async Task<bool> EnsureInitializedAsync()
    {
        if (IsDisposed)
            return false;

        if (IsBrowserReady)
        {
            SyncBounds();
            return true;
        }

        if (_hwnd == IntPtr.Zero)
        {
            _pendingInitialize = true;
            return false;
        }

        await _initLock.WaitAsync();
        try
        {
            if (IsDisposed)
                return false;

            if (IsBrowserReady)
            {
                SyncBounds();
                return true;
            }

            IsInitializing = true;
            _pendingInitialize = false;

            Directory.CreateDirectory(_profileDirectory);
            Directory.CreateDirectory(_downloadsDirectory);

            ReportStatus($"Starting WebView2 for {Service.DisplayName}...");
            if (_environment is null)
            {
                var browserArgs = WebView2ArgumentsBuilder.BuildBrowserArguments(_settings);
                var envOptions = new CoreWebView2EnvironmentOptions(additionalBrowserArguments: browserArgs);
                _environment = await CoreWebView2Environment.CreateAsync(
                    browserExecutableFolder: null,
                    userDataFolder: _profileDirectory,
                    options: envOptions);
                _logHub?.Info($"[{Service.DisplayName}] WebView2 args: {browserArgs}");
            }

            if (IsDisposed || _hwnd == IntPtr.Zero)
                return false;

            var controller = await _environment.CreateCoreWebView2ControllerAsync(_hwnd);
            if (IsDisposed || _hwnd == IntPtr.Zero)
            {
                try
                {
                    controller.Close();
                }
                catch
                {
                    // Abaikan error saat menutup controller yang baru dibuat setelah host ditutup
                }
                return false;
            }

            _controller = controller;
            _controller.DefaultBackgroundColor = NativeWindowHelper.WebViewDarkBackground;
            _controller.AcceleratorKeyPressed += OnAcceleratorKeyPressed;
            var core = _controller.CoreWebView2;

            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsSwipeNavigationEnabled = false;
            core.Settings.AreDefaultScriptDialogsEnabled = true;
            core.Settings.AreBrowserAcceleratorKeysEnabled = true;
            core.Settings.IsWebMessageEnabled = true;

            _controller.ZoomFactor = _zoomFactor;
            RefreshBounds();

            core.SourceChanged += (_, _) =>
            {
                CurrentUrl = core.Source;
                UrlChanged?.Invoke(this, CurrentUrl);
            };
            core.NavigationStarting += OnNavigationStarting;
            core.NavigationCompleted += (_, e) =>
            {
                if (e.IsSuccess)
                {
                    ReportStatus($"{Service.DisplayName} loaded.", logToHub: false);
                    if (_isBackgroundMonitoring)
                        ApplyBackgroundMonitoringState();
                    if (_reducedMotion || _forceSmoothAnimations)
                        ApplyMotionEmulationState();
                }
                else if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
                    ReportStatus($"{Service.DisplayName} navigation failed: {e.WebErrorStatus}", isWarning: true);
            };
            core.NewWindowRequested += OnNewWindowRequested;
            core.LaunchingExternalUriScheme += OnLaunchingExternalUriScheme;
            core.PermissionRequested += OnPermissionRequested;
            core.DownloadStarting += OnDownloadStarting;
            core.WebMessageReceived += OnWebMessageReceived;
            core.NotificationReceived += OnWebNotificationReceived;
            core.ProcessFailed += OnProcessFailed;

            await core.AddScriptToExecuteOnDocumentCreatedAsync(ActivityObserverScript);

            if (IsDisposed || _controller is null || _hwnd == IntPtr.Zero)
            {
                CloseController();
                return false;
            }

            if (_reducedMotion || _forceSmoothAnimations)
                ApplyMotionEmulationState();

            core.Navigate(Service.HomeUrl);
            IsBrowserReady = true;

            _logHub?.Info($"[{Service.DisplayName}] WebView2 initialized with isolated profile.");
            Dispatcher.UIThread.Post(SyncBounds, DispatcherPriority.Background);
            return true;
        }
        catch (WebView2RuntimeNotFoundException)
        {
            IsBrowserReady = false;
            _environment = null;
            CloseController();
            const string missingMsg = "Microsoft Edge WebView2 Runtime is not installed on this Windows system.";
            ReportStatus(missingMsg, isError: true);
            RuntimeMissing?.Invoke(this, missingMsg);
            return false;
        }
        catch (Exception ex)
        {
            // Reset state agar percobaan ulang (retry) tetap dimungkinkan.
            IsBrowserReady = false;
            CloseController();
            ReportStatus($"WebView2 failed for {Service.DisplayName}: {ex.Message}", isError: true);
            return false;
        }
        finally
        {
            IsInitializing = false;
            _initLock.Release();
        }
    }

    public void NavigateHome()
    {
        if (!IsBrowserReady || _controller is null)
        {
            _ = EnsureInitializedAsync();
            return;
        }

        try
        {
            _controller.CoreWebView2.Navigate(Service.HomeUrl);
        }
        catch
        {
            CloseController();
            _environment = null;
            _ = EnsureInitializedAsync();
        }
    }

    public void Reload()
    {
        if (!IsBrowserReady || _controller is null)
        {
            _ = EnsureInitializedAsync();
            return;
        }

        try
        {
            _controller.CoreWebView2.Reload();
        }
        catch
        {
            CloseController();
            _environment = null;
            _ = EnsureInitializedAsync();
        }
    }

    public void GoBack()
    {
        if (_controller?.CoreWebView2.CanGoBack == true)
            _controller.CoreWebView2.GoBack();
    }

    public void GoForward()
    {
        if (_controller?.CoreWebView2.CanGoForward == true)
            _controller.CoreWebView2.GoForward();
    }

    public void SetZoom(double zoomFactor)
    {
        _zoomFactor = Math.Clamp(zoomFactor, 0.5, 2.0);
        if (_controller is not null)
            _controller.ZoomFactor = _zoomFactor;
    }

    public void SetHostVisible(bool visible)
    {
        _hostVisible = visible;
        IsVisible = visible;

        if (visible)
        {
            CancelPendingSuspend();
            ResumeIfSuspended();
        }

        if (_controller is not null)
        {
            _controller.IsVisible = visible;
            if (visible)
                RefreshBounds();
            else if (_sleepWhenHidden)
                ScheduleSuspendIfHidden();
        }
    }

    public void RefreshBounds()
    {
        if (IsDisposed)
            return;

        SyncBounds();
        Dispatcher.UIThread.Post(SyncBounds, DispatcherPriority.Render);
    }

    public void NotifyWindowMoved()
    {
        if (_controller is null || IsDisposed || _hwnd == IntPtr.Zero || !_hostVisible)
            return;

        try
        {
            _controller.NotifyParentWindowPositionChanged();
        }
        catch
        {
            // Hindari exception jika controller sedang dalam proses teardown
        }
    }

    public void SetBackgroundMonitoring(bool isBackground)
    {
        if (_isBackgroundMonitoring == isBackground)
            return;

        _isBackgroundMonitoring = isBackground;
        ApplyBackgroundMonitoringState();
    }

    public void ApplyReducedMotion(bool enabled)
    {
        _reducedMotion = enabled;
        if (enabled)
            _forceSmoothAnimations = false;
        ApplyMotionEmulationState();
    }

    public void ApplyForceSmoothAnimations(bool enabled)
    {
        _forceSmoothAnimations = enabled;
        if (enabled)
            _reducedMotion = false;
        ApplyMotionEmulationState();
    }

    public void SetSleepWhenHidden(bool enabled)
    {
        _sleepWhenHidden = enabled;
        if (!enabled)
        {
            CancelPendingSuspend();
            ResumeIfSuspended();
        }
        else if (!_hostVisible)
        {
            ScheduleSuspendIfHidden(immediate: true);
        }
    }

    private void ApplyMotionEmulationState()
    {
        if (_controller is null || IsDisposed)
            return;

        try
        {
            var payload = WebView2ArgumentsBuilder.BuildMotionEmulationCdpParameters(_reducedMotion, _forceSmoothAnimations);
            _ = _controller.CoreWebView2.CallDevToolsProtocolMethodAsync("Emulation.setEmulatedMedia", payload);
        }
        catch (Exception ex)
        {
            _logHub?.Warn($"[{Service.DisplayName}] Failed to apply motion emulation via CDP: {ex.Message}");
        }
    }

    private void ScheduleSuspendIfHidden(bool immediate = false)
    {
        if (!IsBrowserReady || _controller is null || IsDisposed || _hostVisible || !_sleepWhenHidden)
            return;

        CancelPendingSuspend();
        var cts = new CancellationTokenSource();
        _suspendCts = cts;
        var token = cts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                if (!immediate)
                    await Task.Delay(1500, token).ConfigureAwait(false);

                if (token.IsCancellationRequested || IsDisposed)
                    return;

                await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    if (token.IsCancellationRequested || IsDisposed || _hostVisible || !_sleepWhenHidden || _controller is null)
                        return;

                    try
                    {
                        var core = _controller.CoreWebView2;
                        if (core.IsSuspended || _controller.IsVisible)
                            return;

                        var suspended = await core.TrySuspendAsync();
                        if (suspended)
                            _logHub?.Info($"[{Service.DisplayName}] Inactive tab suspended to save resources.");
                    }
                    catch (Exception ex)
                    {
                        _logHub?.Warn($"[{Service.DisplayName}] Could not suspend inactive tab: {ex.Message}");
                    }
                });
            }
            catch (OperationCanceledException)
            {
                // Tab kembali aktif sebelum waktu tunda selesai
            }
        }, token);
    }

    private void ResumeIfSuspended()
    {
        if (_controller is null || IsDisposed)
            return;

        try
        {
            var core = _controller.CoreWebView2;
            if (core.IsSuspended)
            {
                core.Resume();
                _logHub?.Info($"[{Service.DisplayName}] Resumed suspended tab.");
            }
        }
        catch
        {
            // Abaikan error saat teardown controller
        }
    }

    private void CancelPendingSuspend()
    {
        if (_suspendCts is null)
            return;

        try
        {
            _suspendCts.Cancel();
        }
        catch
        {
            // Abaikan
        }
        _suspendCts.Dispose();
        _suspendCts = null;
    }

    private void ApplyBackgroundMonitoringState()
    {
        if (!IsBrowserReady || _controller is null || IsDisposed)
            return;

        var flag = _isBackgroundMonitoring ? "true" : "false";
        try
        {
            _ = _controller.CoreWebView2.ExecuteScriptAsync(
                $"window.__mugenaiSetBackgroundMode && window.__mugenaiSetBackgroundMode({flag});");
        }
        catch
        {
            // Abaikan jika controller sedang teardown atau navigasi belum siap
        }
    }

    public async Task<bool> ClearCacheAsync()
    {
        if (_controller is null)
            return false;

        try
        {
            await _controller.CoreWebView2.Profile.ClearBrowsingDataAsync(
                CoreWebView2BrowsingDataKinds.DiskCache);
            ReportStatus($"{Service.DisplayName} disk cache cleared.");
            return true;
        }
        catch (Exception ex)
        {
            ReportStatus($"Failed to clear {Service.DisplayName} cache: {ex.Message}", isError: true);
            return false;
        }
    }

    public async Task<bool> ClearSessionAsync()
    {
        if (_controller is null)
            return false;

        try
        {
            var dataKinds =
                CoreWebView2BrowsingDataKinds.Cookies |
                CoreWebView2BrowsingDataKinds.LocalStorage |
                CoreWebView2BrowsingDataKinds.IndexedDb |
                CoreWebView2BrowsingDataKinds.DiskCache |
                CoreWebView2BrowsingDataKinds.CacheStorage |
                CoreWebView2BrowsingDataKinds.AllSite;

            await _controller.CoreWebView2.Profile.ClearBrowsingDataAsync(dataKinds);
            _sessionMediaPermissions.Clear();
            _controller.CoreWebView2.Navigate(Service.HomeUrl);
            ReportStatus($"{Service.DisplayName} session cleared.");
            return true;
        }
        catch (Exception ex)
        {
            ReportStatus($"Failed to clear {Service.DisplayName} session: {ex.Message}", isError: true);
            return false;
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0)
            return;

        CloseController();
        _subclass?.Dispose();
        _subclass = null;
        NativeWindowHelper.SafeDestroyWindow(ref _hwnd);
        // Jangan dispose _initLock di sini agar EnsureInitializedAsync() yang masih berjalan tidak melempar ObjectDisposedException.
    }

    private void CloseController()
    {
        CancelPendingSuspend();
        if (_controller is not null)
        {
            try
            {
                _controller.Close();
            }
            catch
            {
                // Abaikan error saat shutdown controller
            }
            _controller = null;
        }
        IsBrowserReady = false;
    }

    private void SyncBounds()
    {
        if (_controller is null || IsDisposed || _hwnd == IntPtr.Zero)
            return;

        try
        {
            if (!_hostVisible)
            {
                if (_controller.IsVisible)
                    _controller.IsVisible = false;
                return;
            }

            var stateChanged = false;
            var bounds = NativeWindowHelper.GetPhysicalBounds(_hwnd, this);
            if (_controller.Bounds != bounds)
            {
                _controller.Bounds = bounds;
                stateChanged = true;
            }

            if (!_controller.IsVisible)
            {
                _controller.IsVisible = true;
                stateChanged = true;
            }

            if (stateChanged)
                _controller.NotifyParentWindowPositionChanged();
        }
        catch
        {
            // Hindari exception jika controller sedang dalam proses teardown
        }
    }

    private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
    {
        if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri))
        {
            if (ServicePolicyHelper.ShouldRedirectPostSignInToHome(Service, uri))
            {
                e.Cancel = true;
                ReportStatus($"Google sign-in completed; returning to {Service.DisplayName}...");
                Dispatcher.UIThread.Post(NavigateHome);
                return;
            }

            // Semua navigasi top-level HTTP(S) ke domain di luar layanan dan host OAuth resmi
            // (termasuk klik pengguna, redirect, maupun navigasi programatik) dibuka di browser default Windows.
            if (ServicePolicyHelper.ShouldOpenInExternalBrowser(Service, uri))
            {
                e.Cancel = true;
                try
                {
                    Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                    ReportStatus($"Opened external link ({uri.Host}) in default browser.");
                }
                catch (Exception ex)
                {
                    ReportStatus($"Failed to open external link: {ex.Message}", isError: true);
                }
                return;
            }
        }

        if (_reducedMotion || _forceSmoothAnimations)
            ApplyMotionEmulationState();

        ReportStatus($"Loading {Service.DisplayName}...", logToHub: false);
    }

    private async void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
    {
        var deferral = e.GetDeferral();
        try
        {
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
                ServicePolicyHelper.ShouldOpenInAuthPopup(Service, uri) &&
                _environment is not null)
            {
                // Popup OAuth / sesama layanan tetap di dalam aplikasi memakai profil WebView2 yang sama.
                var popup = new AuthPopupWindow(
                    Service,
                    _environment,
                    _downloadsDirectory,
                    _logHub,
                    message =>
                    {
                        DownloadCompleted?.Invoke(this, message);
                        NotificationRequested?.Invoke(this, (NotificationSoundKind.TaskCompleted, message));
                    });

                if (TopLevel.GetTopLevel(this) is Window owner)
                    popup.Show(owner);
                else
                    popup.Show();

                var core = await popup.CreateCoreWebViewAsync();
                if (core is not null)
                {
                    e.NewWindow = core;
                    e.Handled = true;
                    _logHub?.Info($"[{Service.DisplayName}] Opened in-app auth popup for {uri.Host}.");
                }
                else
                {
                    popup.Close();
                }
            }
            else if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var externalUri) &&
                     ServicePolicyHelper.ShouldOpenInExternalBrowser(Service, externalUri))
            {
                Process.Start(new ProcessStartInfo(externalUri.AbsoluteUri) { UseShellExecute = true });
                e.Handled = true;
                ReportStatus($"Opened external link ({externalUri.Host}) in default browser.");
            }
        }
        catch (Exception ex)
        {
            ReportStatus($"Popup request failed: {ex.Message}", isError: true);
        }
        finally
        {
            deferral.Complete();
        }
    }

    private async void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
    {
        var uri = Uri.TryCreate(e.Uri, UriKind.Absolute, out var parsed) ? parsed : null;

        if (e.PermissionKind is CoreWebView2PermissionKind.Microphone or CoreWebView2PermissionKind.Camera)
        {
            e.SavesInProfile = false;

            if (uri is null || !ServicePolicyHelper.IsMediaPermissionAllowed(Service, uri))
            {
                e.State = CoreWebView2PermissionState.Deny;
                _logHub?.Warn($"[{Service.DisplayName}] Denied {e.PermissionKind} permission for non-service host ({uri?.Host ?? "unknown"}).");
                return;
            }

            var cacheKey = (uri.Host.ToLowerInvariant(), e.PermissionKind);
            if (_sessionMediaPermissions.TryGetValue(cacheKey, out var cachedAllowed))
            {
                e.State = cachedAllowed ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                return;
            }

            // Minta persetujuan eksplisit pengguna melalui modal GitHub Dark sebelum mengizinkan kamera/mikrofon.
            var deferral = e.GetDeferral();
            try
            {
                var permissionLabel = e.PermissionKind == CoreWebView2PermissionKind.Microphone ? "Microphone" : "Camera";
                NotificationRequested?.Invoke(this, (NotificationSoundKind.AttentionRequired, $"{Service.DisplayName} requested {permissionLabel} permission."));

                var granted = await Dispatcher.UIThread.InvokeAsync(async () =>
                {
                    var dialog = new ConfirmDialogWindow(
                        title: $"Allow {permissionLabel} Access?",
                        message: $"{Service.DisplayName} ({uri.Host}) is requesting access to your {permissionLabel.ToLowerInvariant()} for this session.",
                        confirmLabel: "Allow",
                        cancelLabel: "Deny",
                        isDanger: false);

                    if (TopLevel.GetTopLevel(this) is Window owner && owner.IsVisible)
                        return await dialog.ShowDialog<bool>(owner);

                    var tcs = new TaskCompletionSource<bool>();
                    dialog.Closed += (_, _) => tcs.TrySetResult(dialog.IsConfirmed);
                    dialog.Show();
                    return await tcs.Task;
                });

                _sessionMediaPermissions[cacheKey] = granted;
                e.State = granted ? CoreWebView2PermissionState.Allow : CoreWebView2PermissionState.Deny;
                _logHub?.Info($"[{Service.DisplayName}] User {(granted ? "allowed" : "denied")} {permissionLabel} access for {uri.Host}.");
            }
            catch (Exception ex)
            {
                e.State = CoreWebView2PermissionState.Deny;
                _logHub?.Warn($"[{Service.DisplayName}] Media permission prompt failed; defaulted to Deny: {ex.Message}");
            }
            finally
            {
                deferral.Complete();
            }
            return;
        }

        if (e.PermissionKind == CoreWebView2PermissionKind.Notifications)
        {
            e.State = ServicePolicyHelper.IsServiceHost(Service, uri)
                ? CoreWebView2PermissionState.Allow
                : CoreWebView2PermissionState.Deny;
            return;
        }

        e.State = CoreWebView2PermissionState.Default;
    }

    private void OnWebNotificationReceived(object? sender, CoreWebView2NotificationReceivedEventArgs e)
    {
        e.Handled = true;
        NotificationRequested?.Invoke(this, (NotificationSoundKind.AttentionRequired, $"{Service.DisplayName} web notification received."));
    }

    private void OnWebMessageReceived(object? sender, CoreWebView2WebMessageReceivedEventArgs e)
    {
        if (!Uri.TryCreate(e.Source, UriKind.Absolute, out var sourceUri) ||
            !ServicePolicyHelper.IsServiceHost(Service, sourceUri))
        {
            return;
        }

        try
        {
            var raw = e.TryGetWebMessageAsString();
            if (string.IsNullOrWhiteSpace(raw))
                return;

            using var doc = JsonDocument.Parse(raw);
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var tEl) ? tEl.GetString() : null;
            var reason = root.TryGetProperty("reason", out var rEl) ? rEl.GetString() ?? "activity" : "activity";

            if (string.Equals(type, "task_completed", StringComparison.OrdinalIgnoreCase))
                NotificationRequested?.Invoke(this, (NotificationSoundKind.TaskCompleted, reason));
            else if (string.Equals(type, "attention_required", StringComparison.OrdinalIgnoreCase))
                NotificationRequested?.Invoke(this, (NotificationSoundKind.AttentionRequired, reason));
        }
        catch
        {
            // Abaikan pesan halaman yang bukan format internal observer MuGenAI
        }
    }

    private void OnDownloadStarting(object? sender, CoreWebView2DownloadStartingEventArgs e)
    {
        var targetPath = DownloadFileHelper.ResolveUniqueTargetPath(
            _downloadsDirectory,
            e.DownloadOperation.ResultFilePath,
            e.DownloadOperation.Uri);
        var fileName = Path.GetFileName(targetPath);

        e.ResultFilePath = targetPath;
        e.Handled = true;

        e.DownloadOperation.StateChanged += (_, _) =>
        {
            if (e.DownloadOperation.State == CoreWebView2DownloadState.Completed)
            {
                var message = $"Downloaded {fileName} to data/downloads.";
                _logHub?.Info($"[{Service.DisplayName}] {message}");
                DownloadCompleted?.Invoke(this, message);
                NotificationRequested?.Invoke(this, (NotificationSoundKind.TaskCompleted, message));
            }
            else if (e.DownloadOperation.State == CoreWebView2DownloadState.Interrupted)
            {
                ReportStatus($"Download interrupted: {fileName}", isWarning: true);
            }
        };

        ReportStatus($"Downloading {fileName}...");
    }

    private void OnAcceleratorKeyPressed(object? sender, CoreWebView2AcceleratorKeyPressedEventArgs e)
    {
        if (e.KeyEventKind is not (CoreWebView2KeyEventKind.KeyDown or CoreWebView2KeyEventKind.SystemKeyDown))
            return;

        var isCtrl = (GetKeyState(VkControl) & 0x8000) != 0;
        var isAlt = (GetKeyState(VkMenu) & 0x8000) != 0;
        var isShift = (GetKeyState(VkShift) & 0x8000) != 0;

        if (ShortcutKeyMapper.TryMapCtrlShortcut(e.VirtualKey, isCtrl, isAlt, isShift, out var action))
        {
            e.Handled = true;
            Dispatcher.UIThread.Post(() => ShortcutPressed?.Invoke(this, action));
        }
    }

    private void OnLaunchingExternalUriScheme(object? sender, CoreWebView2LaunchingExternalUriSchemeEventArgs e)
    {
        e.Cancel = true;

        if (e.IsUserInitiated &&
            Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
            ServicePolicyHelper.IsAllowedExternalUriScheme(uri))
        {
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                ReportStatus($"Opened external {uri.Scheme} link in default app.");
            }
            catch (Exception ex)
            {
                ReportStatus($"Failed to open external {uri.Scheme} link: {ex.Message}", isError: true);
            }
            return;
        }

        ReportStatus($"Blocked external URI scheme: {e.Uri}", isWarning: true);
    }

    private void OnProcessFailed(object? sender, CoreWebView2ProcessFailedEventArgs e)
    {
        ReportStatus($"{Service.DisplayName} browser process failed: {e.ProcessFailedKind}", isError: true);

        if (IsDisposed)
            return;

        var action = WebView2RecoveryPolicy.ResolveAction(e.ProcessFailedKind.ToString());
        if (action == WebView2RecoveryAction.Reinitialize)
        {
            CloseController();
            _environment = null;

            if (WebView2RecoveryPolicy.TryConsumeRecoverySlot(_recentAutoRecoveries, DateTimeOffset.UtcNow))
            {
                ReportStatus($"Recovering {Service.DisplayName} WebView2 process...", isWarning: true);
                Dispatcher.UIThread.Post(() => _ = EnsureInitializedAsync());
            }
            else
            {
                ReportStatus($"{Service.DisplayName} WebView2 stopped unexpectedly. Click Reload or Home to restart.", isError: true);
            }
            return;
        }

        if (action == WebView2RecoveryAction.Reload)
        {
            if (WebView2RecoveryPolicy.TryConsumeRecoverySlot(_recentAutoRecoveries, DateTimeOffset.UtcNow))
            {
                ReportStatus($"Reloading {Service.DisplayName} after {e.ProcessFailedKind}...", isWarning: true);
                Dispatcher.UIThread.Post(() =>
                {
                    if (!IsDisposed)
                        Reload();
                });
            }
            else
            {
                ReportStatus($"{Service.DisplayName} renderer failed repeatedly. Click Reload or Home to recover.", isError: true);
            }
        }
    }

    private void ReportStatus(string message, bool isWarning = false, bool isError = false, bool logToHub = true)
    {
        if (logToHub)
        {
            if (isError)
                _logHub?.Error($"[{Service.DisplayName}] {message}");
            else if (isWarning)
                _logHub?.Warn($"[{Service.DisplayName}] {message}");
            else
                _logHub?.Info($"[{Service.DisplayName}] {message}");
        }

        StatusChanged?.Invoke(this, message);
    }

    private const int VkShift = 0x10;
    private const int VkControl = 0x11;
    private const int VkMenu = 0x12;

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int nVirtKey);
}
