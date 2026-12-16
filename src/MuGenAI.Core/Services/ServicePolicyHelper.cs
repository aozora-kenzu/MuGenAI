using MuGenAI.Core.Models;

namespace MuGenAI.Core.Services;

// Kebijakan navigasi eksternal, popup OAuth, dan izin perangkat (kamera/mikrofon) per layanan.
public static class ServicePolicyHelper
{
    private static readonly string[] SharedOAuthHosts =
    [
        "accounts.google.com",
        "myaccount.google.com",
        "consent.google.com",
        "gds.google.com",
        "accounts.meta.com",
        "auth.meta.com",
        "www.facebook.com",
        "www.instagram.com",
        "ogs.google.com"
    ];

    public static bool IsServiceHost(ServiceDefinition service, Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || !IsHttpOrHttps(uri))
            return false;

        if (!Uri.TryCreate(service.HomeUrl, UriKind.Absolute, out var homeUri))
            return false;

        return MatchesHost(uri.Host, homeUri.Host);
    }

    public static bool ShouldOpenInAuthPopup(ServiceDefinition service, Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || !IsHttpOrHttps(uri))
            return false;

        if (ServiceCatalog.IsAllowedAuthHost(service.Id, uri) || IsServiceHost(service, uri))
            return true;

        foreach (var sharedHost in SharedOAuthHosts)
        {
            if (MatchesHost(uri.Host, sharedHost))
                return true;
        }

        return false;
    }

    // Semua navigasi top-level HTTP(S) di luar host layanan dan host OAuth resmi (termasuk redirect/programatik/popup)
    // diarahkan ke browser default Windows.
    public static bool ShouldOpenInExternalBrowser(ServiceDefinition service, Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || !IsHttpOrHttps(uri))
            return false;

        return !ShouldOpenInAuthPopup(service, uri);
    }

    // Izin kamera/mikrofon dipisah dari allowlist popup OAuth dan dibatasi pada host tepat (exact host) layanan:
    // hanya host utama (mis. muse.ai, www.muse.ai, gemini.google.com), menolak subdomain bebas seperti foo.muse.ai.
    public static bool IsMediaPermissionAllowed(ServiceDefinition service, Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri || !IsHttpOrHttps(uri))
            return false;

        if (!Uri.TryCreate(service.HomeUrl, UriKind.Absolute, out var homeUri))
            return false;

        var host = uri.Host;
        var homeHost = homeUri.Host;
        if (host.Equals(homeHost, StringComparison.OrdinalIgnoreCase))
            return true;

        // Izinkan varian www. hanya untuk apex domain 2-label (mis. muse.ai -> www.muse.ai).
        if (homeHost.Count(c => c == '.') == 1 &&
            host.Equals("www." + homeHost, StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return false;
    }

    private static bool IsHttpOrHttps(Uri uri) =>
        uri.Scheme.Equals(Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase) ||
        uri.Scheme.Equals(Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase);

    private static bool MatchesHost(string host, string allowedHost) =>
        host.Equals(allowedHost, StringComparison.OrdinalIgnoreCase) ||
        host.EndsWith("." + allowedHost, StringComparison.OrdinalIgnoreCase);
}
