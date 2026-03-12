using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChromeSettingsNet.Models;

public enum PolicyCategory
{
    Privacy,
    Security,
    Network,
    Extensions,
    Annoyances,
    Performance,
    AiAssistant,
    Other
}

public enum PolicyHiveTarget
{
    CurrentUser,
    LocalMachine
}

public sealed class PolicyTemplateRoot
{
    [JsonPropertyName("policy_definitions")]
    public List<PolicyTemplateDefinition> PolicyDefinitions { get; set; } = [];
}

public sealed class PolicyTemplateDefinition
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("caption")]
    public string Caption { get; set; } = string.Empty;

    [JsonPropertyName("desc")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("type")]
    public string Type { get; set; } = string.Empty;

    [JsonPropertyName("supported_on")]
    public List<string> SupportedOn { get; set; } = [];

    [JsonPropertyName("tags")]
    public List<string> Tags { get; set; } = [];

    [JsonPropertyName("items")]
    public List<PolicyTemplateItem> Items { get; set; } = [];

    [JsonPropertyName("example_value")]
    public JsonElement ExampleValue { get; set; }
}

public sealed class PolicyTemplateItem
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("caption")]
    public string Caption { get; set; } = string.Empty;

    [JsonPropertyName("value")]
    public JsonElement Value { get; set; }
}

public sealed class PolicyCatalogItem
{
    public required PolicyTemplateDefinition Definition { get; init; }

    public required PolicyCategory Category { get; init; }

    public required bool AppliesToWindows { get; init; }

    public List<EnumOption> EnumOptions { get; init; } = [];

    public string DisplayType => Definition.Type;
}

public sealed class EnumOption
{
    public required string Label { get; init; }

    public required string JsonValue { get; init; }
}

public sealed class PolicyStoredValue : IEquatable<PolicyStoredValue>
{
    public bool IsConfigured { get; init; }

    public string? JsonValue { get; init; }

    public static PolicyStoredValue Unconfigured() => new() { IsConfigured = false };

    public static PolicyStoredValue Configured(string? jsonValue) => new() { IsConfigured = true, JsonValue = jsonValue };

    public bool Equals(PolicyStoredValue? other)
    {
        if (other is null)
        {
            return false;
        }

        return IsConfigured == other.IsConfigured && string.Equals(JsonValue, other.JsonValue, StringComparison.Ordinal);
    }

    public override bool Equals(object? obj) => Equals(obj as PolicyStoredValue);

    public override int GetHashCode() => HashCode.Combine(IsConfigured, JsonValue);

    public string ToDisplayText(string policyType)
    {
        if (!IsConfigured)
        {
            return "<not configured>";
        }

        if (string.IsNullOrWhiteSpace(JsonValue))
        {
            return "<empty>";
        }

        return policyType switch
        {
            "main" => JsonValue == "true" ? "Enabled" : JsonValue == "false" ? "Disabled" : JsonValue,
            "list" => FormatList(JsonValue),
            _ => JsonValue
        };
    }

    private static string FormatList(string json)
    {
        try
        {
            var items = JsonSerializer.Deserialize<List<string>>(json) ?? [];
            return string.Join(", ", items);
        }
        catch
        {
            return json;
        }
    }
}

public sealed class PolicyDraftItem
{
    public required string Name { get; init; }

    public required PolicyCatalogItem CatalogItem { get; init; }

    public required PolicyStoredValue CurrentValue { get; set; }

    public required PolicyStoredValue DraftValue { get; set; }

    public bool IsChanged => !CurrentValue.Equals(DraftValue);
}

public sealed class PolicyOperation
{
    public required string PolicyName { get; init; }

    public required PolicyHiveTarget Target { get; init; }

    public required PolicyStoredValue BeforeValue { get; init; }

    public required PolicyStoredValue AfterValue { get; init; }
}

public sealed class EnvOperation
{
    public required string VariableName { get; init; }

    public string? BeforeValue { get; init; }

    public string? AfterValue { get; init; }

    public EnvironmentVariableTarget Target { get; init; } = EnvironmentVariableTarget.User;
}

public sealed class ApplyChangeSet
{
    public List<PolicyOperation> PolicyOperations { get; init; } = [];

    public EnvOperation? EnvironmentOperation { get; init; }

    public required PolicyHiveTarget TargetHive { get; init; }
}

public sealed class HistoryEntry
{
    public required string Id { get; init; }

    public required DateTimeOffset TimestampUtc { get; init; }

    public required ApplyChangeSet Forward { get; init; }

    public required ApplyChangeSet Inverse { get; init; }

    public string? BackupPath { get; init; }

    public string Result { get; init; } = "Applied";
}

public sealed class HistoryState
{
    public List<HistoryEntry> Entries { get; set; } = [];

    public int Position { get; set; }
}

public sealed class CmdlineValidationResult
{
    public List<string> Tokens { get; init; } = [];

    public List<string> UnknownSwitches { get; init; } = [];

    public List<string> RiskySwitches { get; init; } = [];

    public List<string> ParseErrors { get; init; } = [];

    public string NormalizedValue { get; init; } = string.Empty;
}

public sealed class CommandLineSwitchCatalog
{
    [JsonPropertyName("generated_at_utc")]
    public string GeneratedAtUtc { get; set; } = string.Empty;

    [JsonPropertyName("source")]
    public string Source { get; set; } = string.Empty;

    [JsonPropertyName("source_modules")]
    public List<CommandLineSwitchSourceModule> SourceModules { get; set; } = [];

    [JsonPropertyName("entries")]
    public List<CommandLineSwitchCatalogEntry> Entries { get; set; } = [];

    [JsonPropertyName("switches")]
    public List<string> Switches { get; set; } = [];
}

public sealed class CommandLineSwitchSourceModule
{
    [JsonPropertyName("path")]
    public string Path { get; set; } = string.Empty;

    [JsonPropertyName("archive_url")]
    public string ArchiveUrl { get; set; } = string.Empty;
}

public sealed class CommandLineSwitchCatalogEntry
{
    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("source_path")]
    public string SourcePath { get; set; } = string.Empty;

    [JsonPropertyName("source_url")]
    public string SourceUrl { get; set; } = string.Empty;

    [JsonPropertyName("is_test_only")]
    public bool IsTestOnly { get; set; }
}

public sealed class ChromeVersionInfo
{
    public string InstalledVersion { get; init; } = "Not detected";

    public string Source { get; init; } = "n/a";

    public string? LatestStableVersion { get; init; }

    public DateTimeOffset CheckedAtUtc { get; init; } = DateTimeOffset.UtcNow;

    public string LagNote { get; init; } = string.Empty;
}

public sealed class AppPreset
{
    public PolicyHiveTarget TargetHive { get; set; }

    public string? CommandLineValue { get; set; }

    public Dictionary<string, PolicyStoredValue> PolicyDrafts { get; set; } = [];
}

public sealed class BuiltinPresetCatalog
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("presets")]
    public List<BuiltinPresetDefinition> Presets { get; set; } = [];
}

public sealed class BuiltinPresetDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("tier")]
    public string Tier { get; set; } = string.Empty;

    [JsonPropertyName("includes_risky")]
    public bool IncludesRisky { get; set; }

    [JsonPropertyName("reset_all_policies_to_unconfigured")]
    public bool ResetAllPoliciesToUnconfigured { get; set; }

    [JsonPropertyName("policies")]
    public Dictionary<string, JsonElement> Policies { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    [JsonPropertyName("command_line_full")]
    public List<string> CommandLineFull { get; set; } = [];
}

public sealed class BuiltinPresetApplyResult
{
    public string PresetId { get; init; } = string.Empty;

    public string PresetName { get; init; } = string.Empty;

    public int AppliedPolicyCount { get; init; }

    public int SkippedNonWindowsCount { get; init; }

    public int MissingPolicyCount => MissingPolicyKeys.Count;

    public List<string> MissingPolicyKeys { get; init; } = [];
}

public sealed class BuiltinCommandLinePresetCatalog
{
    [JsonPropertyName("version")]
    public int Version { get; set; } = 1;

    [JsonPropertyName("presets")]
    public List<BuiltinCommandLinePresetDefinition> Presets { get; set; } = [];
}

public sealed class BuiltinCommandLinePresetDefinition
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = string.Empty;

    [JsonPropertyName("name")]
    public string Name { get; set; } = string.Empty;

    [JsonPropertyName("description")]
    public string Description { get; set; } = string.Empty;

    [JsonPropertyName("tier")]
    public string Tier { get; set; } = string.Empty;

    [JsonPropertyName("includes_risky")]
    public bool IncludesRisky { get; set; }

    [JsonPropertyName("action")]
    public string Action { get; set; } = "add";

    [JsonPropertyName("args")]
    public List<string> Args { get; set; } = [];
}

public sealed class CommandLinePresetApplyResult
{
    public string PresetId { get; init; } = string.Empty;

    public string PresetName { get; init; } = string.Empty;

    public int Added { get; init; }

    public int Removed { get; init; }

    public int AlreadyPresent { get; init; }

    public int MissingForRemove { get; init; }
}


