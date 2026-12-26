using Avalonia;
using CommunityToolkit.WinUI.Notifications;
using MuGenAI.App.Services;
using MuGenAI.Core.Models;
using MuGenAI.Core.Paths;
using MuGenAI.Core.Services;

namespace MuGenAI.App;

internal static class Program
{
    public static SingleInstanceService? SingleInstance { get; private set; }
    public static LaunchRequest InitialLaunchRequest { get; private set; } = new(LaunchRequestKind.Default);

    [STAThread]
    public static int Main(string[] args)
    {
        ProcessPerformanceHelper.DisablePowerThrottling();

        var paths = new PortablePaths();
        paths.EnsureDirectories();

        var launchRequest = ResolveLaunchRequest(args);

        using var singleInstance = SingleInstanceService.Acquire(paths.BaseDirectory);
        if (!singleInstance.IsPrimaryInstance)
        {
            singleInstance.SignalPrimaryInstance(launchRequest);
            return 0;
        }

        SingleInstance = singleInstance;
        InitialLaunchRequest = launchRequest;
        try
        {
            BuildAvaloniaApp().StartWithClassicDesktopLifetime(args);
            return 0;
        }
        finally
        {
            SingleInstance = null;
        }
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(new Win32PlatformOptions
            {
                // Bebaskan GPU/DirectComposition sepenuhnya untuk WebView2 agar tidak terjadi konflik
                // double-compositor antara ANGLE/WinUIComposition shell Avalonia dengan WebView2 pada iGPU.
                RenderingMode = [Win32RenderingMode.Software],
                CompositionMode = [Win32CompositionMode.RedirectionSurface]
            })
            .LogToTrace();

    internal static LaunchRequest ResolveLaunchRequest(string[]? args)
    {
        var cliRequest = LaunchArgumentParser.ParseCommandLine(args);
        if (cliRequest.Kind != LaunchRequestKind.Default)
            return cliRequest;

        if (args is null)
            return cliRequest;

        foreach (var arg in args)
        {
            if (string.IsNullOrWhiteSpace(arg))
                continue;

            try
            {
                var parsed = ToastArguments.Parse(arg);
                if (parsed.TryGetValue("profile", out var rawProfile) && ProfileStore.IsSafeProfileId(rawProfile))
                    return new LaunchRequest(LaunchRequestKind.SingleProfile, rawProfile.Trim());

                if (parsed.TryGetValue("service", out var rawSvc) &&
                    Enum.TryParse<ServiceId>(rawSvc, ignoreCase: true, out var svc))
                {
                    var defaultId = svc switch
                    {
                        ServiceId.Gemini => ProfileStore.DefaultGeminiProfileId,
                        ServiceId.ChatGpt => ProfileStore.DefaultChatGptProfileId,
                        ServiceId.Grok => ProfileStore.DefaultGrokProfileId,
                        _ => ProfileStore.DefaultMuseProfileId
                    };
                    return new LaunchRequest(LaunchRequestKind.SingleProfile, defaultId);
                }
            }
            catch
            {
                // Abaikan argumen yang bukan format ToastArguments
            }
        }

        return cliRequest;
    }
}
