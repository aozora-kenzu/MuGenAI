using System.Net;
using System.Security.Cryptography;
using System.Text;
using MuGenAI.Core.Services;

namespace MuGenAI.Core.Tests;

public sealed class Stage4UpdateServiceTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "MuGenAI_Stage4_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void IsNewerVersion_ComparesSemVerCorrectly()
    {
        Assert.True(UpdateService.IsNewerVersion("1.0.0", "1.0.1"));
        Assert.True(UpdateService.IsNewerVersion("v1.0.0", "v1.2.0"));
        Assert.False(UpdateService.IsNewerVersion("1.0.0", "1.0.0"));
        Assert.False(UpdateService.IsNewerVersion("1.1.0", "1.0.9"));
    }

    [Fact]
    public void ParseSha256Hex_ParsesStandardChecksumFile()
    {
        const string expected = "a90207131cd330c46b90c177dcb8c11122c4985746d25e04ed5a4cfcd4022c77";
        var actual = UpdateService.ParseSha256Hex($"{expected}  MuGenAI.exe\r\n");

        Assert.Equal(expected, actual);
        Assert.Null(UpdateService.ParseSha256Hex("not-a-hash"));
    }

    [Fact]
    public void BuildSelfReplaceScript_ContainsPidWaitRollbackAndPreservesData()
    {
        var script = UpdateService.BuildSelfReplaceScript(
            currentPid: 4321,
            currentExePath: @"C:\Portable\MuGenAI\MuGenAI.exe",
            stagedExePath: @"C:\Portable\MuGenAI\data\updates\MuGenAI-v1.0.1.exe.new");

        Assert.Contains("set \"TARGET_PID=4321\"", script);
        Assert.Contains(":rollback_exe", script);
        Assert.Contains("move /Y \"%BAK_EXE%\" \"%CUR_EXE%\"", script);
        Assert.Contains("\r\n", script);
        Assert.DoesNotContain("rmdir", script, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task CheckForUpdatesAsync_Handles404Gracefully()
    {
        using var handler = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));
        using var httpClient = new HttpClient(handler);
        using var updater = new UpdateService(httpClient);

        var result = await updater.CheckForUpdatesAsync("1.0.0");

        Assert.True(result.Success);
        Assert.False(result.UpdateAvailable);
        Assert.Contains("1.0.0", result.Message);
    }

    [Fact]
    public async Task DownloadAndVerifyUpdateAsync_ValidatesSha256AndCleansUpOnMismatch()
    {
        var payload = Encoding.UTF8.GetBytes("FAKE-MUGENAI-PORTABLE-BINARY-v1.0.1");
        var validHash = Convert.ToHexStringLower(SHA256.HashData(payload));
        var exeUrl = new UriBuilder("https", "localhost", 443, "/release/MuGenAI.exe").Uri.AbsoluteUri;
        var shaUrl = new UriBuilder("https", "localhost", 443, "/release/MuGenAI.exe.sha256").Uri.AbsoluteUri;
        var badShaUrl = new UriBuilder("https", "localhost", 443, "/release/bad.sha256").Uri.AbsoluteUri;

        using var handler = new FakeHttpHandler(req =>
        {
            var path = req.RequestUri?.AbsolutePath ?? string.Empty;
            if (path.EndsWith("MuGenAI.exe", StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(payload) };
            if (path.EndsWith("MuGenAI.exe.sha256", StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent($"{validHash}  MuGenAI.exe") };
            if (path.EndsWith("bad.sha256", StringComparison.OrdinalIgnoreCase))
                return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(new string('0', 64) + "  MuGenAI.exe") };
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        });

        using var httpClient = new HttpClient(handler);
        using var updater = new UpdateService(httpClient);

        var okRelease = new AppUpdateCheckResult
        {
            Success = true,
            UpdateAvailable = true,
            LatestVersion = "1.0.1",
            ExeDownloadUrl = exeUrl,
            ChecksumDownloadUrl = shaUrl
        };

        var staged = await updater.DownloadAndVerifyUpdateAsync(okRelease, _tempDir);
        Assert.True(File.Exists(staged));
        Assert.Equal(payload, await File.ReadAllBytesAsync(staged));

        var badRelease = new AppUpdateCheckResult
        {
            Success = true,
            UpdateAvailable = true,
            LatestVersion = "1.0.2",
            ExeDownloadUrl = exeUrl,
            ChecksumDownloadUrl = badShaUrl
        };

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            updater.DownloadAndVerifyUpdateAsync(badRelease, _tempDir));
        Assert.False(File.Exists(Path.Combine(_tempDir, "MuGenAI-v1.0.2.exe.new")));

        // Fail-closed: rilis tanpa asset .sha256 tidak boleh CanSelfUpdate dan harus ditolak saat unduh.
        var missingChecksumRelease = new AppUpdateCheckResult
        {
            Success = true,
            UpdateAvailable = true,
            CurrentVersion = "1.0.0",
            LatestVersion = "1.0.3",
            ExeDownloadUrl = exeUrl,
            ChecksumDownloadUrl = string.Empty
        };

        Assert.False(missingChecksumRelease.CanSelfUpdate);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            updater.DownloadAndVerifyUpdateAsync(missingChecksumRelease, _tempDir));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_PropagatesCancellationOnShutdown()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        using var handler = new FakeHttpHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        using var httpClient = new HttpClient(handler);
        using var updater = new UpdateService(httpClient);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            updater.CheckForUpdatesAsync("1.0.0", cts.Token));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }

    private sealed class FakeHttpHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public FakeHttpHandler(Func<HttpRequestMessage, HttpResponseMessage> responder) =>
            _responder = responder;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_responder(request));
    }
}
