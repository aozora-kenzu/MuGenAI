using Microsoft.Web.WebView2.Core;

namespace MuGenAI.App.Browser;

// Deteksi ketersediaan Microsoft Edge WebView2 Runtime pada mesin Windows (termasuk Windows debloat tanpa Edge).
internal static class WebView2RuntimeHelper
{
    public const string EvergreenBootstrapperUrl = "https://go.microsoft.com/fwlink/p/?LinkId=2124703";

    public static bool IsRuntimeInstalled(out string? version)
    {
        try
        {
            var available = CoreWebView2Environment.GetAvailableBrowserVersionString();
            if (!string.IsNullOrWhiteSpace(available))
            {
                version = available;
                return true;
            }
        }
        catch (WebView2RuntimeNotFoundException)
        {
            // Runtime WebView2 tidak ditemukan di sistem.
        }
        catch
        {
            // Perlakukan error pembacaan runtime sebagai tidak tersedia agar pengguna mendapat panduan unduh.
        }

        version = null;
        return false;
    }
}
