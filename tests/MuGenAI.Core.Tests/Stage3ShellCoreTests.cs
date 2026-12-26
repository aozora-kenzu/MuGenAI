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
        Assert.Equal(1.15, settings.SetZoom(ServiceId.ChatGpt, 1.15));
        Assert.Equal(1.3, settings.SetZoom(ServiceId.Grok, 1.3));
        Assert.Equal(2.0, settings.GetZoom(ServiceId.Muse));
        Assert.Equal(0.5, settings.GetZoom(ServiceId.Gemini));
        Assert.Equal(1.15, settings.GetZoom(ServiceId.ChatGpt));
        Assert.Equal(1.3, settings.GetZoom(ServiceId.Grok));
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

    [Fact]
    public void ShortcutKeyMapper_MapsCtrlShortcutsAndIgnoresOtherModifiers()
    {
        Assert.True(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.Vk1, true, false, false, out var a1));
        Assert.Equal(AppShortcutAction.SelectMuse, a1);

        Assert.True(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.Vk2, true, false, false, out var a2));
        Assert.Equal(AppShortcutAction.SelectGemini, a2);

        Assert.True(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.Vk3, true, false, false, out var a3));
        Assert.Equal(AppShortcutAction.ToggleSplit, a3);

        Assert.True(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.VkR, true, false, false, out var ar));
        Assert.Equal(AppShortcutAction.Reload, ar);

        Assert.True(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.VkL, true, false, false, out var al));
        Assert.Equal(AppShortcutAction.ToggleLiveLogs, al);

        Assert.True(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.VkQ, true, false, false, out var aq));
        Assert.Equal(AppShortcutAction.Exit, aq);

        // Jangan cegat jika tanpa Ctrl, atau memakai Shift/Alt (mis. AltGr / Ctrl+Shift+R).
        Assert.False(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.VkL, false, false, false, out _));
        Assert.False(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.VkR, true, false, true, out _));
        Assert.False(ShortcutKeyMapper.TryMapCtrlShortcut(ShortcutKeyMapper.Vk1, true, true, false, out _));
        Assert.False(ShortcutKeyMapper.TryMapCtrlShortcut(0x43, true, false, false, out _)); // Ctrl+C
    }

    [Fact]
    public void WebView2ArgumentsBuilder_AppliesPerformanceFlagsAndReducedMotionCdp()
    {
        var defaultArgs = WebView2ArgumentsBuilder.BuildBrowserArguments(new AppSettings());
        Assert.Contains("--disable-background-timer-throttling", defaultArgs);
        Assert.Contains("--disable-renderer-backgrounding", defaultArgs);
        Assert.Contains("--disable-features=CalculateNativeWinOcclusion", defaultArgs);
        Assert.DoesNotContain("--disable-gpu-vsync", defaultArgs);
        Assert.DoesNotContain("--enable-zero-copy", defaultArgs);
        Assert.DoesNotContain("--disable-direct-composition", defaultArgs);

        var tuned = new AppSettings
        {
            DisableGpuVsync = true,
            EnableGpuRasterZeroCopy = true,
            DisableDirectComposition = true
        };
        var tunedArgs = WebView2ArgumentsBuilder.BuildBrowserArguments(tuned);
        Assert.Contains("--disable-gpu-vsync", tunedArgs);
        Assert.Contains("--enable-gpu-rasterization", tunedArgs);
        Assert.Contains("--enable-zero-copy", tunedArgs);
        Assert.Contains("--disable-direct-composition", tunedArgs);

        Assert.Contains("\"prefers-reduced-motion\",\"value\":\"reduce\"", WebView2ArgumentsBuilder.BuildReducedMotionCdpParameters(true));
        Assert.Equal("{\"features\":[]}", WebView2ArgumentsBuilder.BuildReducedMotionCdpParameters(false));

        Assert.Contains("\"prefers-reduced-motion\",\"value\":\"reduce\"", WebView2ArgumentsBuilder.BuildMotionEmulationCdpParameters(reducedMotion: true, forceSmoothAnimations: true));
        Assert.Contains("\"prefers-reduced-motion\",\"value\":\"no-preference\"", WebView2ArgumentsBuilder.BuildMotionEmulationCdpParameters(reducedMotion: false, forceSmoothAnimations: true));
        Assert.Equal("{\"features\":[]}", WebView2ArgumentsBuilder.BuildMotionEmulationCdpParameters(reducedMotion: false, forceSmoothAnimations: false));
    }

    [Fact]
    public void AppSettings_ForceSmoothAnimationsDefaultsTrueAndPersists()
    {
        var paths = new PortablePaths(_tempDir);
        var store = new SettingsStore(paths);

        var defaults = store.LoadSettings();
        Assert.True(defaults.ForceSmoothAnimations);
        Assert.False(defaults.ReducedMotion);
        Assert.False(defaults.OpenLastWorkspaceOnStartup);

        defaults.ForceSmoothAnimations = false;
        defaults.ReducedMotion = true;
        defaults.OpenLastWorkspaceOnStartup = true;
        store.SaveSettings(defaults);

        var reloaded = store.LoadSettings();
        Assert.False(reloaded.ForceSmoothAnimations);
        Assert.True(reloaded.ReducedMotion);
        Assert.True(reloaded.OpenLastWorkspaceOnStartup);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
            Directory.Delete(_tempDir, recursive: true);
    }
}
