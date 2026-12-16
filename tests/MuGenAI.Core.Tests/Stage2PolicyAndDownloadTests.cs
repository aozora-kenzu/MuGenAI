using MuGenAI.Core.Models;
using MuGenAI.Core.Services;

namespace MuGenAI.Core.Tests;

public sealed class Stage2PolicyAndDownloadTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "MuGenAI_Stage2_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void SanitizeFileName_StripsTraversalAndInvalidChars()
    {
        Assert.Equal("report_2026_.pdf", DownloadFileHelper.ResolveSafeFileName(@"..\..\report:2026?.pdf", null));
        Assert.Equal("download", DownloadFileHelper.SanitizeFileName("   ...  "));
        Assert.Equal("_CON.txt", DownloadFileHelper.SanitizeFileName("CON.txt"));
    }

    [Fact]
    public void ResolveSafeFileName_FallsBackToUriSegment()
    {
        var sourceUri = new UriBuilder("https", "localhost", 443, "/files/my%20export%2001.png", "?token=abc").Uri.AbsoluteUri;
        var name = DownloadFileHelper.ResolveSafeFileName(
            suggestedPathOrName: null,
            sourceUri: sourceUri);

        Assert.Equal("my export 01.png", name);
    }

    [Fact]
    public void ResolveUniqueTargetPath_AppendsNumericSuffixOnCollision()
    {
        Directory.CreateDirectory(_tempDir);
        File.WriteAllText(Path.Combine(_tempDir, "notes.txt"), "v1");
        File.WriteAllText(Path.Combine(_tempDir, "notes (1).txt"), "v2");

        var resolved = DownloadFileHelper.ResolveUniqueTargetPath(_tempDir, "notes.txt", null);

        Assert.Equal(Path.Combine(_tempDir, "notes (2).txt"), resolved);
    }

    [Fact]
    public void ServicePolicyHelper_RoutesAuthPopupsAndExternalLinksProperly()
    {
        var museHome = new Uri(ServiceCatalog.Muse.HomeUrl);
        var googleAuth = new UriBuilder("https", "accounts.google.com", 443, "/o/oauth2/v2/auth").Uri;
        var geminiApp = new UriBuilder("https", "gemini.google.com", 443, "/app").Uri;
        var external = new UriBuilder("https", "github.com", 443, "/aozora-kenzu/MuGenAI").Uri;

        Assert.True(ServicePolicyHelper.IsServiceHost(ServiceCatalog.Muse, museHome));
        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Muse, googleAuth));
        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Gemini, geminiApp));
        Assert.False(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Muse, external));

        // Navigasi eksternal satu-tab ke domain luar diarahkan ke browser default, bukan host layanan/OAuth.
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Muse, external));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Muse, museHome));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Muse, googleAuth));

        // Kebijakan kamera/mikrofon dipisah dari allowlist popup OAuth dan dibatasi pada host tepat (exact host) layanan.
        var museWww = new UriBuilder("https", "www.muse.ai", 443, "/").Uri;
        var museSubdomain = new UriBuilder("https", "foo.muse.ai", 443, "/").Uri;
        var geminiSubdomain = new UriBuilder("https", "foo.gemini.google.com", 443, "/").Uri;

        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Gemini, external));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Muse, googleAuth));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Gemini, googleAuth));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Muse, museSubdomain));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Gemini, geminiSubdomain));
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Gemini, geminiApp));
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Muse, museHome));
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Muse, museWww));

        // Subdomain layanan tetap diizinkan untuk navigasi internal (bukan eksternal), hanya media yang exact host.
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Muse, museSubdomain));
    }

    [Fact]
    public void ServicePolicyHelper_AllowsGoogleAccountCookiePropagationOnlyOnAuthPaths()
    {
        var setSid = new UriBuilder("https", "www.google.com", 443, "/accounts/SetSID", "?ssdc=1").Uri;
        var regionalSetSid = new UriBuilder("https", "www.google.co.id", 443, "/accounts/SetSID", "?ssdc=1").Uri;
        var checkCookie = new UriBuilder("https", "www.google.com", 443, "/CheckCookie").Uri;
        var ytAccounts = new UriBuilder("https", "accounts.youtube.com", 443, "/accounts/SetSID").Uri;
        var googleSearch = new UriBuilder("https", "www.google.com", 443, "/search", "?q=mugenai").Uri;
        var googleRoot = new UriBuilder("https", "www.google.com", 443, "/").Uri;

        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Gemini, setSid));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Gemini, regionalSetSid));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Gemini, checkCookie));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Gemini, ytAccounts));

        // Halaman non-auth di www.google.com (mis. search) tetap diarahkan ke browser default.
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Gemini, googleSearch));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Gemini, googleRoot));

        // Pastikan jalur propagasi cookie tidak membuka izin kamera/mikrofon.
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Gemini, setSid));
    }

    [Fact]
    public void ServicePolicyHelper_AllowsOnlySafeExternalUriSchemes()
    {
        Assert.True(ServicePolicyHelper.IsAllowedExternalUriScheme(new Uri("mailto:aozora@botsec.dev")));
        Assert.True(ServicePolicyHelper.IsAllowedExternalUriScheme(new Uri("tel:+628123456789")));

        Assert.False(ServicePolicyHelper.IsAllowedExternalUriScheme(new Uri("file:///C:/Windows/System32/cmd.exe")));
        Assert.False(ServicePolicyHelper.IsAllowedExternalUriScheme(new Uri("javascript:alert(1)")));
        Assert.False(ServicePolicyHelper.IsAllowedExternalUriScheme(new Uri("ms-msdt:/id")));
        Assert.False(ServicePolicyHelper.IsAllowedExternalUriScheme(null));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
