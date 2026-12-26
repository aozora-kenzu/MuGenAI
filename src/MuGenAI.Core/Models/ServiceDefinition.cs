namespace MuGenAI.Core.Models;

public enum ServiceId
{
    Muse,
    Gemini,
    ChatGpt,
    Grok
}

public sealed record ServiceDefinition(
    ServiceId Id,
    string DisplayName,
    string HomeUrl,
    string ProfileFolderName,
    IReadOnlyList<string> AllowedAuthHosts);

public static class ServiceCatalog
{
    public static ServiceDefinition Muse { get; } = new(
        ServiceId.Muse,
        "Muse",
        "https://muse.ai",
        "muse",
        ["muse.ai", "accounts.google.com"]);

    public static ServiceDefinition Gemini { get; } = new(
        ServiceId.Gemini,
        "Gemini",
        "https://gemini.google.com",
        "gemini",
        ["gemini.google.com", "accounts.google.com", "myaccount.google.com"]);

    public static ServiceDefinition ChatGpt { get; } = new(
        ServiceId.ChatGpt,
        "ChatGPT",
        "https://chatgpt.com",
        "chatgpt",
        [
            "chatgpt.com",
            "chat.openai.com",
            "auth.openai.com",
            "auth0.openai.com",
            "login.openai.com",
            "accounts.google.com"
        ]);

    public static ServiceDefinition Grok { get; } = new(
        ServiceId.Grok,
        "Grok",
        "https://grok.com",
        "grok",
        [
            "grok.com",
            "auth.grokusercontent.com",
            "accounts.x.ai",
            "auth.x.ai",
            "login.x.ai",
            "accounts.spacexsi.com",
            "auth.spacexsi.com",
            "accounts.google.com"
        ]);

    public static IReadOnlyList<ServiceDefinition> All { get; } = [Muse, Gemini, ChatGpt, Grok];

    public static ServiceDefinition Get(ServiceId id) => id switch
    {
        ServiceId.Muse => Muse,
        ServiceId.Gemini => Gemini,
        ServiceId.ChatGpt => ChatGpt,
        ServiceId.Grok => Grok,
        _ => Muse
    };

    public static bool IsAllowedAuthHost(ServiceId id, Uri? uri)
    {
        if (uri is null || !uri.IsAbsoluteUri)
            return false;

        var host = uri.Host;
        foreach (var allowed in Get(id).AllowedAuthHosts)
        {
            if (host.Equals(allowed, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + allowed, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
