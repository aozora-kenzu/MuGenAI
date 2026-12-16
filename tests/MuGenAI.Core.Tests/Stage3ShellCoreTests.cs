using MuGenAI.Core.Models;
using MuGenAI.Core.Paths;
using MuGenAI.Core.Services;

namespace MuGenAI.Core.Tests;

public sealed class Stage3ShellCoreTests : IDisposable
{
    private readonly string _tempDir = Path.Combine(Path.GetTempPath(), "MuGenAI_Stage3_" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void AppSettings_ZoomIsClampedPerService()
    {
        var settings = new AppSettings();

        Assert.Equal(2.0, settings.SetZoom(ServiceId.Muse, 3.5));
        Assert.Equal(0.5, settings.SetZoom(ServiceId.Gemini, 0.1));
        Assert.Equal(2.0, settings.GetZoom(ServiceId.Muse));
        Assert.Equal(0.5, settings.GetZoom(ServiceId.Gemini));
    }

    [Fact]
    public void HotkeyGestureParser_ParsesValidGesturesAndFallsBackSafely()
    {
        Assert.True(HotkeyGestureParser.TryParse("ctrl+alt+a", out var parsed));
        Assert.Equal("Ctrl+Alt+A", parsed.NormalizedGesture);
        Assert.Equal((uint)'A', parsed.VirtualKey);
        Assert.Equal(HotkeyGestureParser.ModControl | HotkeyGestureParser.ModAlt | HotkeyGestureParser.ModNoRepeat, parsed.Modifiers);

        var fallback = HotkeyGestureParser.ParseOrDefault("invalid-gesture");
        Assert.Equal("Ctrl+Alt+M", fallback.NormalizedGesture);
    }

    [Fact]
    public void LogHub_RedactsSensitiveValuesAndRaisesEvents()
    {
        var paths = new PortablePaths(_tempDir);
        var hub = new LogHub(paths);
        LogEntry? captured = null;
        hub.EntryAdded += (_, entry) => captured = entry;

        hub.Info("Auth header Bearer secretToken12345 and api_key=sk_live_abc999");

        Assert.NotNull(captured);
        Assert.DoesNotContain("secretToken12345", captured!.Message);
        Assert.DoesNotContain("sk_live_abc999", captured.Message);
        Assert.Contains("[REDACTED]", captured.Message);
        Assert.Single(hub.GetSnapshot());
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
