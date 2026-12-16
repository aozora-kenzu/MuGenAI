using Avalonia;
using MuGenAI.App.Services;
using MuGenAI.Core.Paths;

namespace MuGenAI.App;

internal static class Program
{
    public static SingleInstanceService? SingleInstance { get; private set; }

    [STAThread]
    public static int Main(string[] args)
    {
        var paths = new PortablePaths();
        paths.EnsureDirectories();

        using var singleInstance = SingleInstanceService.Acquire(paths.BaseDirectory);
        if (!singleInstance.IsPrimaryInstance)
        {
            singleInstance.SignalPrimaryInstance();
            return 0;
        }

        SingleInstance = singleInstance;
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
            .LogToTrace();
}
