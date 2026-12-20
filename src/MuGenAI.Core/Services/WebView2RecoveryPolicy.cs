namespace MuGenAI.Core.Services;

// Aksi pemulihan otomatis untuk peristiwa kegagalan proses WebView2.
public enum WebView2RecoveryAction
{
    None,
    Reload,
    Reinitialize
}

// Kebijakan pemulihan kegagalan proses WebView2 beserta pembatas laju (rate limit) agar tidak terjadi loop crash.
public static class WebView2RecoveryPolicy
{
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromSeconds(30);
    public const int DefaultMaxAttempts = 2;

    public static WebView2RecoveryAction ResolveAction(string? processFailedKindName)
    {
        if (string.IsNullOrWhiteSpace(processFailedKindName))
            return WebView2RecoveryAction.None;

        return processFailedKindName.Trim() switch
        {
            "BrowserProcessExited" => WebView2RecoveryAction.Reinitialize,
            "RenderProcessExited" => WebView2RecoveryAction.Reload,
            "RenderProcessUnresponsive" => WebView2RecoveryAction.Reload,
            "FrameRenderProcessExited" => WebView2RecoveryAction.Reload,
            _ => WebView2RecoveryAction.None
        };
    }

    public static bool TryConsumeRecoverySlot(
        Queue<DateTimeOffset> recentRecoveries,
        DateTimeOffset now,
        int maxAttempts = DefaultMaxAttempts,
        TimeSpan? window = null)
    {
        ArgumentNullException.ThrowIfNull(recentRecoveries);

        var activeWindow = window ?? DefaultWindow;
        while (recentRecoveries.Count > 0 && now - recentRecoveries.Peek() > activeWindow)
            recentRecoveries.Dequeue();

        if (recentRecoveries.Count >= maxAttempts)
            return false;

        recentRecoveries.Enqueue(now);
        return true;
    }
}
