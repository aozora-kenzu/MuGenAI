using MuGenAI.Core.Models;

namespace MuGenAI.Core.Services;

// Kebijakan navigasi eksternal, popup OAuth, skema URI eksternal, dan izin perangkat (kamera/mikrofon) per layanan.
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

    private static readonly string[] SafeExternalUriSchemes =
    [
        "mailto",
        "tel"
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

        // Izinkan jalur propagasi cookie/sesi login Google (mis. www.google.com/accounts/SetSID, CheckCookie)
        // tanpa membuka seluruh www.google.com (seperti /search) di dalam WebView2.
        if (IsGoogleAccountAuthRoute(uri))
            return true;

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

    // Hanya izinkan skema eksternal non-HTTP yang aman (mailto:, tel:); tolak fail-closed skema berisiko (file:, ms-msdt:, dll.).
    public static bool IsAllowedExternalUriScheme(Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
            return false;

        foreach (var scheme in SafeExternalUriSchemes)
        {
            if (uri.Scheme.Equals(scheme, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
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

    private static bool IsGoogleAccountAuthRoute(Uri uri)
    {
        if (!IsGoogleAuthPropagationHost(uri.Host))
            return false;

        var path = uri.AbsolutePath;
        return path.StartsWith("/accounts/", StringComparison.OrdinalIgnoreCase) ||
               path.Equals("/accounts", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/ServiceLogin", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/CheckCookie", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/SetSID", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/SetOSID", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/signin/", StringComparison.OrdinalIgnoreCase) ||
               path.StartsWith("/o/oauth2/", StringComparison.OrdinalIgnoreCase);
    }

    private static bool IsGoogleAuthPropagationHost(string host)
    {
        if (host.Equals("google.com", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("www.google.com", StringComparison.OrdinalIgnoreCase) ||
            host.Equals("accounts.youtube.com", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        // Dukung domain Google regional untuk redirect SetSID/CheckCookie (mis. www.google.co.id, www.google.com.sg, www.google.de).
        var lower = host.ToLowerInvariant();
        if (lower.StartsWith("www.google.", StringComparison.Ordinal))
        {
            var suffix = lower["www.google.".Length..];
            var parts = suffix.Split('.');
            if (parts.Length == 1 && parts[0].Length == 2 && parts[0].All(char.IsAsciiLetter))
                return true;
            if (parts.Length == 2 &&
                (parts[0] is "co" or "com") &&
                parts[1].Length == 2 &&
                parts[1].All(char.IsAsciiLetter))
            {
                return true;
            }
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
