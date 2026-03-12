using System.Text.Json;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class PolicyCategorizer
{
    private readonly Dictionary<string, PolicyCategory> _overrides;

    public PolicyCategorizer(string overridesPath)
    {
        _overrides = LoadOverrides(overridesPath);
    }

    public PolicyCategory Categorize(PolicyTemplateDefinition policy)
    {
        if (_overrides.TryGetValue(policy.Name, out var category))
        {
            return category;
        }

        var blob = $"{policy.Name} {policy.Caption} {policy.Description} {string.Join(' ', policy.Tags)}".ToLowerInvariant();

        if (ContainsAny(blob, "privacy", "telemetry", "metrics", "anonymized", "report", "tracking", "phishing", "safe browsing", "safebrowsing", "history", "cookies"))
        {
            return PolicyCategory.Privacy;
        }

        if (ContainsAny(blob, "security", "certificate", "sandbox", "remote", "attack", "authentication", "device security", "secure", "password", "webrtc"))
        {
            return PolicyCategory.Security;
        }

        if (ContainsAny(blob, "proxy", "network", "dns", "quic", "socket", "ip", "rtc", "bandwidth", "url pattern"))
        {
            return PolicyCategory.Network;
        }

        if (ContainsAny(blob, "extension", "plugin", "web store", "addon", "apps"))
        {
            return PolicyCategory.Extensions;
        }

        if (ContainsAny(blob, "media router", "cast", "autoplay", "ui", "toolbar", "notification", "suggestion", "home button", "new tab", "tab organizer", "compare"))
        {
            return PolicyCategory.Annoyances;
        }

        if (ContainsAny(blob, "performance", "cache", "background", "render", "optimization", "resource", "memory", "cpu", "timer"))
        {
            return PolicyCategory.Performance;
        }

        if (ContainsAny(blob, "genai", "ai", "assistant", "help me", "model", "wallpaper", "vc background", "devtoolsgenai"))
        {
            return PolicyCategory.AiAssistant;
        }

        return PolicyCategory.Other;
    }

    private static bool ContainsAny(string text, params string[] terms) => terms.Any(text.Contains);

    private static Dictionary<string, PolicyCategory> LoadOverrides(string path)
    {
        if (!File.Exists(path))
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }

        try
        {
            var map = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(path), JsonDefaults.SerializerOptions)
                      ?? new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var result = new Dictionary<string, PolicyCategory>(StringComparer.OrdinalIgnoreCase);

            foreach (var (key, value) in map)
            {
                if (TryParseCategory(value, out var category))
                {
                    result[key] = category;
                }
            }

            return result;
        }
        catch
        {
            return new(StringComparer.OrdinalIgnoreCase);
        }
    }

    private static bool TryParseCategory(string input, out PolicyCategory category)
    {
        switch (input.Trim().ToLowerInvariant())
        {
            case "privacy":
                category = PolicyCategory.Privacy;
                return true;
            case "security":
                category = PolicyCategory.Security;
                return true;
            case "network":
                category = PolicyCategory.Network;
                return true;
            case "extensions":
                category = PolicyCategory.Extensions;
                return true;
            case "annoyances":
            case "ux/annoyances":
                category = PolicyCategory.Annoyances;
                return true;
            case "performance":
                category = PolicyCategory.Performance;
                return true;
            case "ai/assistant":
            case "aiassistant":
                category = PolicyCategory.AiAssistant;
                return true;
            default:
                category = PolicyCategory.Other;
                return false;
        }
    }
}
