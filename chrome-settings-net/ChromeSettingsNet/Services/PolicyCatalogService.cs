using System.Text.Json;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class PolicyCatalogService
{
    private const string PolicyCatalogUrl = "https://chromeenterprise.google/static/json/policy_templates_en-US.json";

    private readonly AppPathsService _paths;
    private readonly PolicyCategorizer _categorizer;

    public PolicyCatalogService(AppPathsService paths, PolicyCategorizer categorizer)
    {
        _paths = paths;
        _categorizer = categorizer;
    }

    public IReadOnlyList<PolicyCatalogItem> LoadCatalog()
    {
        if (!File.Exists(_paths.PolicyCatalogPath))
        {
            return [];
        }

        var json = File.ReadAllText(_paths.PolicyCatalogPath);
        var root = JsonSerializer.Deserialize<PolicyTemplateRoot>(json, JsonDefaults.SerializerOptions) ?? new PolicyTemplateRoot();

        var items = new List<PolicyCatalogItem>(root.PolicyDefinitions.Count);
        foreach (var definition in root.PolicyDefinitions.Where(d => !string.IsNullOrWhiteSpace(d.Name)))
        {
            items.Add(new PolicyCatalogItem
            {
                Definition = definition,
                Category = _categorizer.Categorize(definition),
                AppliesToWindows = SupportsWindows(definition),
                EnumOptions = BuildEnumOptions(definition)
            });
        }

        var deduplicated = items
            .GroupBy(i => i.Definition.Name, StringComparer.OrdinalIgnoreCase)
            .Select(SelectPreferredPolicy)
            .ToList();

        return deduplicated
            .OrderBy(i => i.Category)
            .ThenBy(i => i.Definition.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task RefreshCatalogAsync(CancellationToken cancellationToken = default)
    {
        using var client = new HttpClient();
        var content = await client.GetStringAsync(PolicyCatalogUrl, cancellationToken);
        File.WriteAllText(_paths.PolicyCatalogPath, content);
    }

    private static bool SupportsWindows(PolicyTemplateDefinition definition)
    {
        if (definition.SupportedOn.Count == 0)
        {
            return true;
        }

        foreach (var entry in definition.SupportedOn)
        {
            if (entry.StartsWith("chrome.*:", StringComparison.OrdinalIgnoreCase) ||
                entry.StartsWith("chrome.win:", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }

    private static List<EnumOption> BuildEnumOptions(PolicyTemplateDefinition definition)
    {
        var options = new List<EnumOption>();
        if (definition.Items.Count == 0)
        {
            return options;
        }

        foreach (var item in definition.Items)
        {
            var raw = item.Value.ValueKind == JsonValueKind.Undefined
                ? "null"
                : item.Value.GetRawText();

            options.Add(new EnumOption
            {
                Label = string.IsNullOrWhiteSpace(item.Caption) ? item.Name : item.Caption,
                JsonValue = raw
            });
        }

        return options;
    }

    private static PolicyCatalogItem SelectPreferredPolicy(IGrouping<string, PolicyCatalogItem> group)
    {
        return group
            .OrderByDescending(i => i.AppliesToWindows)
            .ThenByDescending(i => HasWinSpecificSupport(i.Definition))
            .ThenByDescending(i => i.Definition.SupportedOn.Count)
            .ThenBy(i => i.Definition.Caption, StringComparer.OrdinalIgnoreCase)
            .First();
    }

    private static bool HasWinSpecificSupport(PolicyTemplateDefinition definition)
    {
        return definition.SupportedOn.Any(s => s.StartsWith("chrome.win:", StringComparison.OrdinalIgnoreCase));
    }
}
