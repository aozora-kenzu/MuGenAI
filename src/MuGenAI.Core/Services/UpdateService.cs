using System.Diagnostics;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace MuGenAI.Core.Services;

// Hasil pengecekan pembaruan aplikasi MuGenAI dari GitHub Releases.
public sealed class AppUpdateCheckResult
{
    public bool Success { get; set; }
    public bool UpdateAvailable { get; set; }
    public string CurrentVersion { get; set; } = string.Empty;
    public string LatestVersion { get; set; } = string.Empty;
    public string ReleaseUrl { get; set; } = string.Empty;
    public string ExeDownloadUrl { get; set; } = string.Empty;
    public string ChecksumDownloadUrl { get; set; } = string.Empty;
    public string Message { get; set; } = string.Empty;

    public bool CanSelfUpdate =>
        UpdateAvailable &&
        !string.IsNullOrWhiteSpace(ExeDownloadUrl) &&
        !string.IsNullOrWhiteSpace(ChecksumDownloadUrl);
}

// Paket pembaruan yang telah diunduh dan lolos verifikasi SHA-256.
public sealed record VerifiedUpdatePackage(string StagedPath, string ExpectedSha256);

// Layanan pengecekan rilis terbaru GitHub Releases (aozora-kenzu/MuGenAI), verifikasi SHA-256,
// serta pembuat skrip self-replace atomic Update & Restart tanpa menyentuh folder data/.
public sealed partial class UpdateService : IDisposable
{
    private const string RepoOwner = "aozora-kenzu";
    private const string RepoName = "MuGenAI";

    private readonly HttpClient _httpClient;
    private readonly bool _ownsHttpClient;

    public UpdateService(HttpClient? httpClient = null)
    {
        if (httpClient is null)
        {
            _httpClient = CreateDefaultHttpClient();
            _ownsHttpClient = true;
        }
        else
        {
            _httpClient = httpClient;
            _ownsHttpClient = false;
        }
    }

    public async Task<AppUpdateCheckResult> CheckForUpdatesAsync(
        string currentVersion,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var apiUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";
            using var response = await _httpClient.GetAsync(apiUrl, cancellationToken).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                var statusMsg = (int)response.StatusCode == 404
                    ? $"No published release found yet. Running MuGenAI v{NormalizeVersion(currentVersion)}."
                    : $"Release check returned HTTP {(int)response.StatusCode}.";

                return new AppUpdateCheckResult
                {
                    Success = (int)response.StatusCode == 404,
                    UpdateAvailable = false,
                    CurrentVersion = NormalizeVersion(currentVersion),
                    Message = statusMsg
                };
            }

            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
            var root = doc.RootElement;

            var tag = root.TryGetProperty("tag_name", out var tagEl) ? tagEl.GetString() ?? string.Empty : string.Empty;
            var htmlUrl = root.TryGetProperty("html_url", out var urlEl) ? urlEl.GetString() ?? string.Empty : string.Empty;
            var latestClean = NormalizeVersion(tag);
            var currentClean = NormalizeVersion(currentVersion);

            var exeUrl = string.Empty;
            var shaUrl = string.Empty;
            if (root.TryGetProperty("assets", out var assetsEl) && assetsEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var asset in assetsEl.EnumerateArray())
                {
                    var name = asset.TryGetProperty("name", out var nEl) ? nEl.GetString() ?? string.Empty : string.Empty;
                    var dl = asset.TryGetProperty("browser_download_url", out var dEl) ? dEl.GetString() ?? string.Empty : string.Empty;
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(dl))
                        continue;

                    if (string.Equals(name, "MuGenAI.exe", StringComparison.OrdinalIgnoreCase) ||
                        (string.IsNullOrWhiteSpace(exeUrl) && name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)))
                    {
                        exeUrl = dl;
                    }
                    else if (string.Equals(name, "MuGenAI.exe.sha256", StringComparison.OrdinalIgnoreCase) ||
                             (string.IsNullOrWhiteSpace(shaUrl) && name.EndsWith(".exe.sha256", StringComparison.OrdinalIgnoreCase)))
                    {
                        shaUrl = dl;
                    }
                }
            }

            var isNewer = IsNewerVersion(currentClean, latestClean);
            var hasVerifiedAssets = !string.IsNullOrWhiteSpace(exeUrl) && !string.IsNullOrWhiteSpace(shaUrl);
            var message = isNewer
                ? (hasVerifiedAssets
                    ? $"New version v{latestClean} is available."
                    : $"New version v{latestClean} is available, but SHA-256 checksum asset is missing.")
                : $"MuGenAI v{currentClean} is up to date.";

            return new AppUpdateCheckResult
            {
                Success = true,
                UpdateAvailable = isNewer,
                CurrentVersion = currentClean,
                LatestVersion = latestClean,
                ReleaseUrl = htmlUrl,
                ExeDownloadUrl = exeUrl,
                ChecksumDownloadUrl = shaUrl,
                Message = message
            };
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            return new AppUpdateCheckResult
            {
                Success = false,
                CurrentVersion = NormalizeVersion(currentVersion),
                Message = $"Update check failed: {ex.Message}"
            };
        }
    }

    public async Task<string> DownloadAndVerifyUpdateAsync(
        AppUpdateCheckResult release,
        string updatesDir,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var package = await DownloadAndVerifyUpdatePackageAsync(
            release,
            updatesDir,
            progress,
            cancellationToken).ConfigureAwait(false);
        return package.StagedPath;
    }

    public async Task<VerifiedUpdatePackage> DownloadAndVerifyUpdatePackageAsync(
        AppUpdateCheckResult release,
        string updatesDir,
        IProgress<string>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(release);
        if (string.IsNullOrWhiteSpace(release.ExeDownloadUrl))
            throw new InvalidOperationException("Portable executable download URL was not found in the GitHub release.");
        if (string.IsNullOrWhiteSpace(release.ChecksumDownloadUrl))
            throw new InvalidOperationException("SHA-256 checksum asset is required for verified self-update.");

        Directory.CreateDirectory(updatesDir);
        var safeVersion = Regex.Replace(
            string.IsNullOrWhiteSpace(release.LatestVersion) ? "latest" : release.LatestVersion,
            @"[^A-Za-z0-9._-]",
            "_");
        var stagedPath = Path.Combine(updatesDir, $"MuGenAI-v{safeVersion}.exe.new");

        try
        {
            progress?.Report($"Downloading MuGenAI v{release.LatestVersion}...");
            using (var response = await _httpClient.GetAsync(release.ExeDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                await using var netStream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
                await using var fileStream = File.Create(stagedPath);
                await netStream.CopyToAsync(fileStream, cancellationToken).ConfigureAwait(false);
            }

            progress?.Report("Verifying SHA-256 checksum...");
            var checksumRaw = await _httpClient.GetStringAsync(release.ChecksumDownloadUrl, cancellationToken).ConfigureAwait(false);
            var expectedHash = ParseSha256Hex(checksumRaw)
                ?? throw new InvalidOperationException("Failed to parse expected SHA-256 checksum from release asset.");

            var actualHash = await ComputeFileSha256Async(stagedPath, cancellationToken).ConfigureAwait(false);
            if (!string.Equals(expectedHash, actualHash, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"SHA-256 verification failed (expected {expectedHash[..12]}..., got {actualHash[..12]}...).");

            return new VerifiedUpdatePackage(stagedPath, expectedHash);
        }
        catch
        {
            if (File.Exists(stagedPath))
            {
                try { File.Delete(stagedPath); } catch { }
            }
            throw;
        }
    }

    public static void LaunchSelfReplaceUpdater(
        int currentPid,
        string currentExePath,
        string stagedExePath,
        string updatesDir,
        string? expectedSha256 = null)
    {
        Directory.CreateDirectory(updatesDir);
        var scriptPath = Path.Combine(updatesDir, "apply-update.bat");
        var scriptContent = BuildSelfReplaceScript(currentPid, currentExePath, stagedExePath, expectedSha256);

        // Skrip batch wajib ASCII-only + CRLF agar stabil di cmd.exe Windows.
        File.WriteAllText(scriptPath, scriptContent, Encoding.ASCII);

        var process = Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/C \"\"{scriptPath}\"\"",
            WorkingDirectory = updatesDir,
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        });

        if (process is null)
            throw new InvalidOperationException("Failed to launch self-replace updater script.");
    }

    public static string BuildSelfReplaceScript(
        int currentPid,
        string currentExePath,
        string stagedExePath,
        string? expectedSha256 = null)
    {
        string? normalizedHash = null;
        if (!string.IsNullOrWhiteSpace(expectedSha256))
        {
            var trimmedHash = expectedSha256.Trim();
            var parsedHash = ParseSha256Hex(trimmedHash);
            if (trimmedHash.Length != 64 || parsedHash is null)
                throw new ArgumentException("Expected SHA-256 must be a 64-character hexadecimal string.", nameof(expectedSha256));

            normalizedHash = parsedHash;
        }

        var sb = new StringBuilder();
        sb.Append("@echo off\r\n");
        sb.Append("setlocal EnableExtensions\r\n");
        sb.Append($"set \"TARGET_PID={currentPid}\"\r\n");
        sb.Append($"set \"CUR_EXE={currentExePath}\"\r\n");
        sb.Append($"set \"NEW_EXE={stagedExePath}\"\r\n");
        if (normalizedHash is not null)
            sb.Append($"set \"EXPECTED_SHA256={normalizedHash}\"\r\n");
        sb.Append("set \"BAK_EXE=%CUR_EXE%.bak\"\r\n");
        sb.Append("set \"UPDATE_LOG=%~dp0update-last.log\"\r\n");
        sb.Append("set \"EXIT_CODE=0\"\r\n");
        sb.Append("if not exist \"%NEW_EXE%\" (\r\n");
        sb.Append("  echo [ERROR] Staged executable not found: %NEW_EXE% > \"%UPDATE_LOG%\"\r\n");
        sb.Append("  set \"EXIT_CODE=2\"\r\n");
        sb.Append("  goto finish_error\r\n");
        sb.Append(")\r\n");
        sb.Append("set \"PID_EXITED=0\"\r\n");
        sb.Append("for /L %%i in (1,1,30) do (\r\n");
        sb.Append("  tasklist /FI \"PID eq %TARGET_PID%\" 2>nul | find \"%TARGET_PID%\" >nul\r\n");
        sb.Append("  if errorlevel 1 (\r\n");
        sb.Append("    set \"PID_EXITED=1\"\r\n");
        sb.Append(normalizedHash is not null ? "    goto verify_staged_hash\r\n" : "    goto backup_exe\r\n");
        sb.Append("  )\r\n");
        sb.Append("  ping -n 2 127.0.0.1 >nul\r\n");
        sb.Append(")\r\n");
        sb.Append("if \"%PID_EXITED%\"==\"0\" (\r\n");
        sb.Append("  echo [ERROR] Timed out waiting for PID %TARGET_PID% to exit. > \"%UPDATE_LOG%\"\r\n");
        sb.Append("  set \"EXIT_CODE=3\"\r\n");
        sb.Append("  goto finish_error\r\n");
        sb.Append(")\r\n");
        if (normalizedHash is not null)
        {
            sb.Append(":verify_staged_hash\r\n");
            sb.Append("set \"ACTUAL_SHA256=\"\r\n");
            sb.Append("for /f \"skip=1 delims=\" %%H in ('certutil -hashfile \"%NEW_EXE%\" SHA256 2^>nul') do (\r\n");
            sb.Append("  if not defined ACTUAL_SHA256 set \"ACTUAL_SHA256=%%H\"\r\n");
            sb.Append(")\r\n");
            sb.Append("set \"ACTUAL_SHA256=%ACTUAL_SHA256: =%\"\r\n");
            sb.Append("if /I not \"%ACTUAL_SHA256%\"==\"%EXPECTED_SHA256%\" (\r\n");
            sb.Append("  echo [ERROR] Staged executable SHA-256 mismatch before install. > \"%UPDATE_LOG%\"\r\n");
            sb.Append("  if exist \"%NEW_EXE%\" del /F /Q \"%NEW_EXE%\" >nul 2>nul\r\n");
            sb.Append("  set \"EXIT_CODE=6\"\r\n");
            sb.Append("  goto finish_error\r\n");
            sb.Append(")\r\n");
        }
        sb.Append(":backup_exe\r\n");
        sb.Append("if exist \"%BAK_EXE%\" del /F /Q \"%BAK_EXE%\" >nul 2>nul\r\n");
        sb.Append("set \"BACKUP_OK=0\"\r\n");
        sb.Append("if not exist \"%CUR_EXE%\" (\r\n");
        sb.Append("  set \"BACKUP_OK=1\"\r\n");
        sb.Append("  goto replace_exe\r\n");
        sb.Append(")\r\n");
        sb.Append("for /L %%b in (1,1,15) do (\r\n");
        sb.Append("  move /Y \"%CUR_EXE%\" \"%BAK_EXE%\" >nul 2>nul\r\n");
        sb.Append("  if not errorlevel 1 (\r\n");
        sb.Append("    set \"BACKUP_OK=1\"\r\n");
        sb.Append("    goto replace_exe\r\n");
        sb.Append("  )\r\n");
        sb.Append("  ping -n 2 127.0.0.1 >nul\r\n");
        sb.Append(")\r\n");
        sb.Append("if \"%BACKUP_OK%\"==\"0\" (\r\n");
        sb.Append("  echo [ERROR] Failed to move current executable to backup: %CUR_EXE% > \"%UPDATE_LOG%\"\r\n");
        sb.Append("  set \"EXIT_CODE=4\"\r\n");
        sb.Append("  goto finish_error\r\n");
        sb.Append(")\r\n");
        sb.Append(":replace_exe\r\n");
        sb.Append("set \"REPLACE_OK=0\"\r\n");
        sb.Append("for /L %%j in (1,1,15) do (\r\n");
        sb.Append("  move /Y \"%NEW_EXE%\" \"%CUR_EXE%\" >nul 2>nul\r\n");
        sb.Append("  if not errorlevel 1 (\r\n");
        sb.Append("    set \"REPLACE_OK=1\"\r\n");
        sb.Append("    goto verify_new\r\n");
        sb.Append("  )\r\n");
        sb.Append("  ping -n 2 127.0.0.1 >nul\r\n");
        sb.Append(")\r\n");
        sb.Append("goto rollback_exe\r\n");
        sb.Append(":verify_new\r\n");
        sb.Append("if not exist \"%CUR_EXE%\" goto rollback_exe\r\n");
        sb.Append("for %%F in (\"%CUR_EXE%\") do if %%~zF LEQ 0 goto rollback_exe\r\n");
        if (normalizedHash is not null)
        {
            sb.Append("set \"INSTALLED_SHA256=\"\r\n");
            sb.Append("for /f \"skip=1 delims=\" %%H in ('certutil -hashfile \"%CUR_EXE%\" SHA256 2^>nul') do (\r\n");
            sb.Append("  if not defined INSTALLED_SHA256 set \"INSTALLED_SHA256=%%H\"\r\n");
            sb.Append(")\r\n");
            sb.Append("set \"INSTALLED_SHA256=%INSTALLED_SHA256: =%\"\r\n");
            sb.Append("if /I not \"%INSTALLED_SHA256%\"==\"%EXPECTED_SHA256%\" goto rollback_exe\r\n");
        }
        sb.Append("if exist \"%BAK_EXE%\" del /F /Q \"%BAK_EXE%\" >nul 2>nul\r\n");
        sb.Append("echo [OK] Updated MuGenAI successfully. > \"%UPDATE_LOG%\"\r\n");
        sb.Append("start \"\" \"%CUR_EXE%\"\r\n");
        sb.Append("del /F /Q \"%~f0\" >nul 2>nul\r\n");
        sb.Append("exit /b 0\r\n");
        sb.Append(":rollback_exe\r\n");
        sb.Append("if exist \"%BAK_EXE%\" (\r\n");
        sb.Append("  move /Y \"%BAK_EXE%\" \"%CUR_EXE%\" >nul 2>nul\r\n");
        sb.Append(")\r\n");
        sb.Append("if exist \"%NEW_EXE%\" del /F /Q \"%NEW_EXE%\" >nul 2>nul\r\n");
        sb.Append("echo [ERROR] Update failed; rolled back previous MuGenAI binary. > \"%UPDATE_LOG%\"\r\n");
        sb.Append("set \"EXIT_CODE=5\"\r\n");
        sb.Append(":finish_error\r\n");
        sb.Append("if exist \"%CUR_EXE%\" start \"\" \"%CUR_EXE%\"\r\n");
        sb.Append("del /F /Q \"%~f0\" >nul 2>nul\r\n");
        sb.Append("exit /b %EXIT_CODE%\r\n");
        return sb.ToString();
    }

    public static string? ParseSha256Hex(string? rawChecksumContent)
    {
        if (string.IsNullOrWhiteSpace(rawChecksumContent))
            return null;

        var match = Sha256HexRegex().Match(rawChecksumContent);
        return match.Success ? match.Groups[1].Value.ToLowerInvariant() : null;
    }

    public static async Task<string> ComputeFileSha256Async(string filePath, CancellationToken cancellationToken = default)
    {
        await using var stream = File.OpenRead(filePath);
        var bytes = await SHA256.HashDataAsync(stream, cancellationToken).ConfigureAwait(false);
        return Convert.ToHexStringLower(bytes);
    }

    public static string NormalizeVersion(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "0.0.0";

        var trimmed = raw.Trim().TrimStart('v', 'V');
        var sepIdx = trimmed.IndexOfAny(['+', '-']);
        return sepIdx > 0 ? trimmed[..sepIdx] : trimmed;
    }

    public static bool IsNewerVersion(string currentVersion, string latestVersion)
    {
        if (!Version.TryParse(NormalizeVersion(currentVersion), out var current))
            return false;
        if (!Version.TryParse(NormalizeVersion(latestVersion), out var latest))
            return false;

        return NormalizeFourPart(latest) > NormalizeFourPart(current);
    }

    public void Dispose()
    {
        if (_ownsHttpClient)
            _httpClient.Dispose();
    }

    private static Version NormalizeFourPart(Version v) =>
        new(Math.Max(0, v.Major), Math.Max(0, v.Minor), Math.Max(0, v.Build), Math.Max(0, v.Revision));

    private static HttpClient CreateDefaultHttpClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromMinutes(3) };
        client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("MuGenAI", "1.0.0"));
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        return client;
    }

    [GeneratedRegex(@"\b([0-9a-fA-F]{64})\b")]
    private static partial Regex Sha256HexRegex();
}
