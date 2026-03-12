using System.Text;
using System.Text.Json;
using ChromeSettingsNet.Models;
using Microsoft.Win32;

namespace ChromeSettingsNet.Services;

public sealed class RegistryPolicyService
{
    private const string ChromePolicyPath = @"SOFTWARE\Policies\Google\Chrome";

    public Dictionary<string, PolicyStoredValue> ReadPolicyStates(PolicyHiveTarget target, IEnumerable<PolicyCatalogItem> catalog)
    {
        var result = new Dictionary<string, PolicyStoredValue>(StringComparer.OrdinalIgnoreCase);
        using var root = OpenRoot(target, writable: false);
        using var chromeKey = root.OpenSubKey(ChromePolicyPath, writable: false);

        foreach (var item in catalog)
        {
            result[item.Definition.Name] = ReadSinglePolicy(chromeKey, item);
        }

        return result;
    }

    public void ApplyPolicyState(PolicyHiveTarget target, PolicyCatalogItem catalogItem, PolicyStoredValue state)
    {
        using var root = OpenRoot(target, writable: true);
        using var chromeKey = root.CreateSubKey(ChromePolicyPath, writable: true)
            ?? throw new InvalidOperationException("Unable to open Chrome policy key.");

        WriteSinglePolicy(chromeKey, catalogItem, state);
    }

    public static string BuildRegHivePath(PolicyHiveTarget target) =>
        target == PolicyHiveTarget.CurrentUser
            ? @"HKEY_CURRENT_USER\SOFTWARE\Policies\Google\Chrome"
            : @"HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Google\Chrome";

    private static RegistryKey OpenRoot(PolicyHiveTarget target, bool writable)
    {
        return target == PolicyHiveTarget.CurrentUser
            ? Registry.CurrentUser
            : Registry.LocalMachine;
    }

    private static PolicyStoredValue ReadSinglePolicy(RegistryKey? chromeKey, PolicyCatalogItem item)
    {
        if (chromeKey is null)
        {
            return PolicyStoredValue.Unconfigured();
        }

        var policyName = item.Definition.Name;
        var type = item.Definition.Type;

        if (type.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            using var listKey = chromeKey.OpenSubKey(policyName, writable: false);
            if (listKey is null)
            {
                return PolicyStoredValue.Unconfigured();
            }

            var names = listKey.GetValueNames();
            if (names.Length == 0)
            {
                return PolicyStoredValue.Unconfigured();
            }

            var values = names
                .OrderBy(n => int.TryParse(n, out var index) ? index : int.MaxValue)
                .Select(n => listKey.GetValue(n)?.ToString() ?? string.Empty)
                .ToList();

            return PolicyStoredValue.Configured(JsonSerializer.Serialize(values));
        }

        var value = chromeKey.GetValue(policyName);
        if (value is null)
        {
            return PolicyStoredValue.Unconfigured();
        }

        return type switch
        {
            "main" => PolicyStoredValue.Configured(ToBoolJson(value)),
            "int" or "int-enum" => PolicyStoredValue.Configured(ToIntJson(value)),
            "dict" => PolicyStoredValue.Configured(ToDictJson(value)),
            _ => PolicyStoredValue.Configured(ToStringJson(value))
        };
    }

    private static void WriteSinglePolicy(RegistryKey chromeKey, PolicyCatalogItem item, PolicyStoredValue state)
    {
        var policyName = item.Definition.Name;
        var type = item.Definition.Type;

        if (type.Equals("list", StringComparison.OrdinalIgnoreCase))
        {
            if (!state.IsConfigured)
            {
                try
                {
                    chromeKey.DeleteSubKeyTree(policyName, throwOnMissingSubKey: false);
                }
                catch
                {
                    // Ignore missing/locked subkeys and continue.
                }

                return;
            }

            var list = DeserializeList(state.JsonValue);
            using var listKey = chromeKey.CreateSubKey(policyName, writable: true)
                ?? throw new InvalidOperationException($"Unable to create list key '{policyName}'.");

            foreach (var valueName in listKey.GetValueNames())
            {
                listKey.DeleteValue(valueName, throwOnMissingValue: false);
            }

            for (var i = 0; i < list.Count; i++)
            {
                listKey.SetValue((i + 1).ToString(), list[i], RegistryValueKind.String);
            }

            return;
        }

        if (!state.IsConfigured)
        {
            chromeKey.DeleteValue(policyName, throwOnMissingValue: false);
            return;
        }

        var json = state.JsonValue ?? "null";
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        switch (type)
        {
            case "main":
                chromeKey.SetValue(policyName, root.ValueKind == JsonValueKind.True ? 1 : 0, RegistryValueKind.DWord);
                break;
            case "int":
            case "int-enum":
                chromeKey.SetValue(policyName, root.GetInt32(), RegistryValueKind.DWord);
                break;
            case "dict":
                chromeKey.SetValue(policyName, root.GetRawText(), RegistryValueKind.String);
                break;
            default:
                if (root.ValueKind == JsonValueKind.String)
                {
                    chromeKey.SetValue(policyName, root.GetString() ?? string.Empty, RegistryValueKind.String);
                }
                else
                {
                    chromeKey.SetValue(policyName, root.GetRawText(), RegistryValueKind.String);
                }
                break;
        }
    }

    public string BuildRegPatch(
        PolicyHiveTarget target,
        IEnumerable<(PolicyCatalogItem Item, PolicyStoredValue Value)> values,
        EnvOperation? envOperation)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();

        var hivePath = BuildRegHivePath(target);
        sb.AppendLine($"[{hivePath}]");

        foreach (var (item, value) in values.OrderBy(v => v.Item.Definition.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (item.Definition.Type.Equals("list", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            sb.AppendLine(BuildRegValueLine(item, value));
        }

        sb.AppendLine();

        foreach (var (item, value) in values.Where(v => v.Item.Definition.Type.Equals("list", StringComparison.OrdinalIgnoreCase)))
        {
            var subPath = $"{hivePath}\\{item.Definition.Name}";
            sb.AppendLine($"[{subPath}]");

            if (!value.IsConfigured)
            {
                sb.AppendLine();
                continue;
            }

            var list = DeserializeList(value.JsonValue);
            for (var i = 0; i < list.Count; i++)
            {
                sb.AppendLine($"\"{i + 1}\"=\"{EscapeRegString(list[i])}\"");
            }

            sb.AppendLine();
        }

        if (envOperation is not null)
        {
            sb.AppendLine($"[{BuildEnvHivePath(envOperation.Target)}]");
            var line = envOperation.AfterValue is null
                ? $"\"{envOperation.VariableName}\"=-"
                : $"\"{envOperation.VariableName}\"=\"{EscapeRegString(envOperation.AfterValue)}\"";
            sb.AppendLine(line);
            sb.AppendLine();
        }

        return sb.ToString();
    }

    private static string BuildRegValueLine(PolicyCatalogItem item, PolicyStoredValue value)
    {
        if (!value.IsConfigured)
        {
            return $"\"{item.Definition.Name}\"=-";
        }

        var json = value.JsonValue ?? "null";
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;

        return item.Definition.Type switch
        {
            "main" => $"\"{item.Definition.Name}\"=dword:{(root.ValueKind == JsonValueKind.True ? "00000001" : "00000000")}",
            "int" or "int-enum" => $"\"{item.Definition.Name}\"=dword:{root.GetInt32():x8}",
            _ => $"\"{item.Definition.Name}\"=\"{EscapeRegString(root.ValueKind == JsonValueKind.String ? root.GetString() ?? string.Empty : root.GetRawText())}\""
        };
    }

    private static string BuildEnvHivePath(EnvironmentVariableTarget target)
    {
        return target switch
        {
            EnvironmentVariableTarget.User => @"HKEY_CURRENT_USER\Environment",
            EnvironmentVariableTarget.Machine => @"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Session Manager\Environment",
            _ => @"HKEY_CURRENT_USER\Environment"
        };
    }

    private static string EscapeRegString(string value)
    {
        return value
            .Replace("\\", "\\\\", StringComparison.Ordinal)
            .Replace("\"", "\\\"", StringComparison.Ordinal);
    }

    private static List<string> DeserializeList(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<string>>(json, JsonDefaults.SerializerOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static string ToBoolJson(object value)
    {
        if (value is int intValue)
        {
            return intValue != 0 ? "true" : "false";
        }

        if (value is string s && bool.TryParse(s, out var parsedBool))
        {
            return parsedBool ? "true" : "false";
        }

        return "false";
    }

    private static string ToIntJson(object value)
    {
        if (value is int intValue)
        {
            return intValue.ToString();
        }

        if (int.TryParse(value.ToString(), out var parsed))
        {
            return parsed.ToString();
        }

        return "0";
    }

    private static string ToDictJson(object value)
    {
        if (value is string text)
        {
            var trimmed = text.Trim();
            if (trimmed.StartsWith('{') || trimmed.StartsWith('['))
            {
                return trimmed;
            }

            return JsonSerializer.Serialize(text);
        }

        return JsonSerializer.Serialize(value.ToString() ?? string.Empty);
    }

    private static string ToStringJson(object value)
    {
        return JsonSerializer.Serialize(value.ToString() ?? string.Empty);
    }
}
