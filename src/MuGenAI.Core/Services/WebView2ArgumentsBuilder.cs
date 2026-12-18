using MuGenAI.Core.Models;

namespace MuGenAI.Core.Services;

// Menyusun argumen Chromium untuk CoreWebView2EnvironmentOptions serta payload CDP Emulation
// berdasarkan pengaturan performa pengguna di AppSettings.
public static class WebView2ArgumentsBuilder
{
    public static string BuildBrowserArguments(AppSettings? settings)
    {
        var args = new List<string>
        {
            "--disable-background-timer-throttling",
            "--disable-backgrounding-occluded-windows",
            "--disable-renderer-backgrounding",
            "--disable-features=CalculateNativeWinOcclusion"
        };

        if (settings is not null)
        {
            if (settings.DisableGpuVsync)
                args.Add("--disable-gpu-vsync");

            if (settings.EnableGpuRasterZeroCopy)
            {
                args.Add("--enable-gpu-rasterization");
                args.Add("--enable-zero-copy");
            }

            if (settings.DisableDirectComposition)
                args.Add("--disable-direct-composition");
        }

        return string.Join(" ", args);
    }

    public static string BuildReducedMotionCdpParameters(bool reducedMotion) =>
        BuildMotionEmulationCdpParameters(reducedMotion, forceSmoothAnimations: false);

    public static string BuildMotionEmulationCdpParameters(bool reducedMotion, bool forceSmoothAnimations)
    {
        if (reducedMotion)
            return "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"reduce\"}]}";

        if (forceSmoothAnimations)
            return "{\"features\":[{\"name\":\"prefers-reduced-motion\",\"value\":\"no-preference\"}]}";

        return "{\"features\":[]}";
    }
}
