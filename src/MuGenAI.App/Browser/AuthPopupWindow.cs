using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using Microsoft.Web.WebView2.Core;
using MuGenAI.Core.Models;
using MuGenAI.Core.Services;

namespace MuGenAI.App.Browser;

// Jendela popup khusus alur OAuth (Google/Muse) yang berbagi CoreWebView2Environment profil layanan induk.
// Menegakkan kebijakan fail-closed untuk izin media/notifikasi dan mengarahkan tautan eksternal ke browser default.
public sealed class AuthPopupWindow : Window
{
    private readonly PopupWebViewHost _host;

    public AuthPopupWindow(
        ServiceDefinition service,
        CoreWebView2Environment environment,
        string downloadsDirectory,
        LogHub? logHub = null,
        Action<string>? onDownloadCompleted = null)
    {
        Title = $"{service.DisplayName} Sign-In";
        Width = 540;
        Height = 700;
        MinWidth = 420;
        MinHeight = 520;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = new SolidColorBrush(Color.Parse("#0d1117"));

        try
        {
            var iconUri = new Uri("avares://MuGenAI/Assets/appicon.png");
            if (AssetLoader.Exists(iconUri))
            {
                using var stream = AssetLoader.Open(iconUri);
                Icon = new WindowIcon(new Bitmap(stream));
            }
        }
        catch
        {
            // Abaikan jika ikon tidak tersedia saat runtime
        }

        _host = new PopupWebViewHost(
            service,
            environment,
            downloadsDirectory,
            logHub,
            onDownloadCompleted,
            onWindowCloseRequested: () => Dispatcher.UIThread.Post(Close));

        Content = _host;
        Closed += (_, _) => _host.DisposeController();
    }

    public Task<CoreWebView2?> CreateCoreWebViewAsync() => _host.CreateCoreWebViewAsync();

    private sealed class PopupWebViewHost : NativeControlHost
    {
        private readonly ServiceDefinition _service;
        private readonly CoreWebView2Environment _environment;
        private readonly string _downloadsDirectory;
        private readonly LogHub? _logHub;
        private readonly Action<string>? _onDownloadCompleted;
        private readonly Action _onWindowCloseRequested;
        private readonly TaskCompletionSource<CoreWebView2?> _readyTcs = new(TaskCreationOptions.RunContinuationsAsynchronously);

        private CoreWebView2Controller? _controller;
        private NativeWindowHelper.HostWindowSubclass? _subclass;
        private IntPtr _hwnd;
        private bool _creating;
        private int _disposed;

        private bool IsDisposed => Volatile.Read(ref _disposed) != 0;

        public PopupWebViewHost(
            ServiceDefinition service,
            CoreWebView2Environment environment,
            string downloadsDirectory,
            LogHub? logHub,
            Action<string>? onDownloadCompleted,
            Action onWindowCloseRequested)
        {
            _service = service;
            _environment = environment;
            _downloadsDirectory = downloadsDirectory;
            _logHub = logHub;
            _onDownloadCompleted = onDownloadCompleted;
            _onWindowCloseRequested = onWindowCloseRequested;
        }

        public Task<CoreWebView2?> CreateCoreWebViewAsync() => _readyTcs.Task;

        protected override IPlatformHandle CreateNativeControlCore(IPlatformHandle parent)
        {
            _hwnd = NativeWindowHelper.CreateChildHostWindow(parent.Handle);
            _subclass?.Dispose();
            _subclass = new NativeWindowHelper.HostWindowSubclass(_hwnd, SyncBounds);
            _ = InitializeControllerAsync();
            return new PlatformHandle(_hwnd, "HWND");
        }

        protected override void DestroyNativeControlCore(IPlatformHandle control)
        {
            DisposeController();
            _subclass?.Dispose();
            _subclass = null;
            NativeWindowHelper.SafeDestroyWindow(ref _hwnd);
        }

        protected override void OnSizeChanged(SizeChangedEventArgs e)
        {
            base.OnSizeChanged(e);
            SyncBounds();
            Dispatcher.UIThread.Post(SyncBounds, DispatcherPriority.Render);
        }

        public void DisposeController()
        {
            Interlocked.Exchange(ref _disposed, 1);
            _readyTcs.TrySetResult(null);
            if (_controller is not null)
            {
                try
                {
                    _controller.Close();
                }
                catch
                {
                    // Abaikan error tutup controller saat jendela ditutup
                }
                _controller = null;
            }
        }

        private async Task InitializeControllerAsync()
        {
            if (IsDisposed || _creating || _hwnd == IntPtr.Zero)
                return;

            _creating = true;
            try
            {
                var controller = await _environment.CreateCoreWebView2ControllerAsync(_hwnd);
                if (IsDisposed || _hwnd == IntPtr.Zero)
                {
                    try
                    {
                        controller.Close();
                    }
                    catch
                    {
                        // Abaikan error saat menutup controller yang baru terbentuk setelah popup ditutup
                    }
                    _readyTcs.TrySetResult(null);
                    return;
                }

                _controller = controller;
                _controller.DefaultBackgroundColor = NativeWindowHelper.WebViewDarkBackground;
                var core = _controller.CoreWebView2;
                core.Settings.IsStatusBarEnabled = false;
                core.Settings.AreDefaultScriptDialogsEnabled = true;

                core.WindowCloseRequested += (_, _) => _onWindowCloseRequested();
                core.NavigationStarting += OnNavigationStarting;
                core.NewWindowRequested += OnNewWindowRequested;
                core.LaunchingExternalUriScheme += OnLaunchingExternalUriScheme;
                core.PermissionRequested += OnPermissionRequested;
                core.DownloadStarting += OnDownloadStarting;

                SyncBounds();
                Dispatcher.UIThread.Post(SyncBounds, DispatcherPriority.Render);
                Dispatcher.UIThread.Post(SyncBounds, DispatcherPriority.Background);
                _readyTcs.TrySetResult(core);
            }
            catch (Exception ex)
            {
                _logHub?.Error($"[{_service.DisplayName}] Auth popup failed to initialize: {ex.Message}");
                _readyTcs.TrySetResult(null);
            }
            finally
            {
                _creating = false;
            }
        }

        private void OnNavigationStarting(object? sender, CoreWebView2NavigationStartingEventArgs e)
        {
            if (Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
                ServicePolicyHelper.ShouldOpenInExternalBrowser(_service, uri))
            {
                e.Cancel = true;
                OpenExternalInDefaultBrowser(uri);
            }
        }

        private void OnNewWindowRequested(object? sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            if (!Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri))
                return;

            if (ServicePolicyHelper.ShouldOpenInExternalBrowser(_service, uri))
            {
                e.Handled = true;
                OpenExternalInDefaultBrowser(uri);
                return;
            }

            if (IsDisposed)
                return;

            if (ServicePolicyHelper.ShouldOpenInAuthPopup(_service, uri) && _controller is not null)
            {
                // Pertahankan navigasi auth lanjutan tetap di jendela popup ini agar tidak lepas ke jendela default WebView2.
                e.Handled = true;
                _controller.CoreWebView2.Navigate(uri.AbsoluteUri);
            }
        }

        private void OnPermissionRequested(object? sender, CoreWebView2PermissionRequestedEventArgs e)
        {
            // Fail-closed: popup OAuth tidak pernah membutuhkan kamera, mikrofon, atau notifikasi.
            if (e.PermissionKind is CoreWebView2PermissionKind.Camera
                or CoreWebView2PermissionKind.Microphone
                or CoreWebView2PermissionKind.Notifications)
            {
                e.SavesInProfile = false;
                e.State = CoreWebView2PermissionState.Deny;
                var host = Uri.TryCreate(e.Uri, UriKind.Absolute, out var parsed) ? parsed.Host : "unknown";
                _logHub?.Warn($"[{_service.DisplayName}] Denied {e.PermissionKind} permission in auth popup ({host}).");
                return;
            }

            e.State = CoreWebView2PermissionState.Default;
        }

        private void OnLaunchingExternalUriScheme(object? sender, CoreWebView2LaunchingExternalUriSchemeEventArgs e)
        {
            e.Cancel = true;

            if (e.IsUserInitiated &&
                Uri.TryCreate(e.Uri, UriKind.Absolute, out var uri) &&
                ServicePolicyHelper.IsAllowedExternalUriScheme(uri))
            {
                OpenExternalInDefaultBrowser(uri);
                return;
            }

            _logHub?.Warn($"[{_service.DisplayName}] Blocked external URI scheme in auth popup: {e.Uri}");
        }

        private void OpenExternalInDefaultBrowser(Uri uri)
        {
            try
            {
                Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
                _logHub?.Info($"[{_service.DisplayName}] Opened external popup link ({uri.Host}) in default browser.");
            }
            catch (Exception ex)
            {
                _logHub?.Error($"[{_service.DisplayName}] Failed to open external popup link: {ex.Message}");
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
                    _logHub?.Info($"[{_service.DisplayName}] {message}");
                    _onDownloadCompleted?.Invoke(message);
                }
            };
        }

        private void SyncBounds()
        {
            if (IsDisposed || _controller is null || _hwnd == IntPtr.Zero)
                return;

            try
            {
                var bounds = NativeWindowHelper.GetPhysicalBounds(_hwnd, this);
                if (_controller.Bounds != bounds)
                    _controller.Bounds = bounds;
                _controller.IsVisible = true;
                _controller.NotifyParentWindowPositionChanged();
            }
            catch
            {
                // Abaikan error saat popup sedang ditutup
            }
        }
    }
}
