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
    public void ServicePolicyHelper_SupportsChatGptEmailAndGoogleLoginOnly()
    {
        var chatGptHome = new Uri(ServiceCatalog.ChatGpt.HomeUrl);
        var chatGptWww = new UriBuilder("https", "www.chatgpt.com", 443, "/").Uri;
        var chatGptSubdomain = new UriBuilder("https", "foo.chatgpt.com", 443, "/").Uri;
        var legacyChat = new UriBuilder("https", "chat.openai.com", 443, "/").Uri;
        var openAiEmailAuth = new UriBuilder("https", "auth.openai.com", 443, "/email-verification").Uri;
        var openAiAuth0 = new UriBuilder("https", "auth0.openai.com", 443, "/login/callback").Uri;
        var openAiLogin = new UriBuilder("https", "login.openai.com", 443, "/u/login").Uri;
        var googleAuth = new UriBuilder("https", "accounts.google.com", 443, "/o/oauth2/v2/auth").Uri;
        var googleRegionalAuth = new UriBuilder("https", "accounts.google.co.id", 443, "/o/oauth2/v2/auth").Uri;
        var googleSetSid = new UriBuilder("https", "www.google.com", 443, "/accounts/SetSID").Uri;
        var googlePostSignIn = new UriBuilder("https", "myaccount.google.com", 443, "/", "?utm_source=sign_in_no_continue").Uri;

        // External / unsupported IdP / marketing links must fail-closed to default browser.
        var openAiPolicies = new UriBuilder("https", "openai.com", 443, "/policies/terms-of-use").Uri;
        var openAiHelp = new UriBuilder("https", "help.openai.com", 443, "/en/").Uri;
        var microsoftLogin = new UriBuilder("https", "login.microsoftonline.com", 443, "/common/oauth2/v2.0/authorize").Uri;
        var appleLogin = new UriBuilder("https", "appleid.apple.com", 443, "/auth/authorize").Uri;

        Assert.True(ServicePolicyHelper.IsServiceHost(ServiceCatalog.ChatGpt, chatGptHome));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, chatGptHome));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, legacyChat));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, openAiEmailAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, openAiAuth0));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, openAiLogin));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, googleAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, googleRegionalAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, googleSetSid));

        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.ChatGpt, openAiEmailAuth));
        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.ChatGpt, googleAuth));
        Assert.True(ServicePolicyHelper.ShouldRedirectPostSignInToHome(ServiceCatalog.ChatGpt, googlePostSignIn));

        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, openAiPolicies));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, openAiHelp));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, microsoftLogin));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.ChatGpt, appleLogin));

        // Media permissions remain exact-host only (chatgpt.com & www.chatgpt.com).
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.ChatGpt, chatGptHome));
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.ChatGpt, chatGptWww));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.ChatGpt, chatGptSubdomain));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.ChatGpt, openAiEmailAuth));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.ChatGpt, googleAuth));
    }

    [Fact]
    public void ServicePolicyHelper_SupportsGrokEmailAndGoogleLoginOnly()
    {
        var grokHome = new Uri(ServiceCatalog.Grok.HomeUrl);
        var grokWww = new UriBuilder("https", "www.grok.com", 443, "/").Uri;
        var grokAuthSub = new UriBuilder("https", "auth.grok.com", 443, "/login").Uri;
        var grokOtherSub = new UriBuilder("https", "foo.grok.com", 443, "/").Uri;
        var grokUserContentAuth = new UriBuilder("https", "auth.grokusercontent.com", 443, "/sign-in").Uri;
        var xAiEmailAuth = new UriBuilder("https", "accounts.x.ai", 443, "/sign-in").Uri;
        var xAiAuthGateway = new UriBuilder("https", "auth.x.ai", 443, "/oauth/callback").Uri;
        var xAiLogin = new UriBuilder("https", "login.x.ai", 443, "/").Uri;
        var spaceXSiAccounts = new UriBuilder("https", "accounts.spacexsi.com", 443, "/sign-in").Uri;
        var spaceXSiAuth = new UriBuilder("https", "auth.spacexsi.com", 443, "/callback").Uri;
        var googleAuth = new UriBuilder("https", "accounts.google.com", 443, "/o/oauth2/v2/auth").Uri;
        var googleRegionalAuth = new UriBuilder("https", "accounts.google.co.id", 443, "/o/oauth2/v2/auth").Uri;
        var googleSetSid = new UriBuilder("https", "www.google.com", 443, "/accounts/SetSID").Uri;
        var googlePostSignIn = new UriBuilder("https", "myaccount.google.com", 443, "/", "?utm_source=sign_in_no_continue").Uri;

        // External / unsupported IdP (X, Apple, GitHub) / non-auth UGC / marketing links must fail-closed to default browser.
        var grokUserContentAssets = new UriBuilder("https", "assets.grokusercontent.com", 443, "/image.png").Uri;
        var xAiLegal = new UriBuilder("https", "x.ai", 443, "/legal/terms-of-service").Uri;
        var xAiDocs = new UriBuilder("https", "docs.x.ai", 443, "/").Uri;
        var xLogin = new UriBuilder("https", "x.com", 443, "/i/flow/login").Uri;
        var twitterOAuth = new UriBuilder("https", "api.twitter.com", 443, "/oauth/authenticate").Uri;
        var appleLogin = new UriBuilder("https", "appleid.apple.com", 443, "/auth/authorize").Uri;
        var githubLogin = new UriBuilder("https", "github.com", 443, "/login/oauth/authorize").Uri;

        Assert.True(ServicePolicyHelper.IsServiceHost(ServiceCatalog.Grok, grokHome));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, grokHome));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, grokAuthSub));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, grokUserContentAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, xAiEmailAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, xAiAuthGateway));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, xAiLogin));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, spaceXSiAccounts));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, spaceXSiAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, googleAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, googleRegionalAuth));
        Assert.False(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, googleSetSid));

        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Grok, grokUserContentAuth));
        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Grok, xAiEmailAuth));
        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Grok, spaceXSiAccounts));
        Assert.True(ServicePolicyHelper.ShouldOpenInAuthPopup(ServiceCatalog.Grok, googleAuth));
        Assert.True(ServicePolicyHelper.ShouldRedirectPostSignInToHome(ServiceCatalog.Grok, googlePostSignIn));

        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, grokUserContentAssets));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, xAiLegal));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, xAiDocs));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, xLogin));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, twitterOAuth));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, appleLogin));
        Assert.True(ServicePolicyHelper.ShouldOpenInExternalBrowser(ServiceCatalog.Grok, githubLogin));

        // Media permissions remain exact-host only (grok.com & www.grok.com).
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Grok, grokHome));
        Assert.True(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Grok, grokWww));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Grok, grokOtherSub));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Grok, grokUserContentAuth));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Grok, xAiEmailAuth));
        Assert.False(ServicePolicyHelper.IsMediaPermissionAllowed(ServiceCatalog.Grok, googleAuth));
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
