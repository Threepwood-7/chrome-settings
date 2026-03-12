using System.Text.Json;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class PolicyValueService
{
    public bool TryCreateStoredValue(PolicyCatalogItem item, bool configured, object? input, out PolicyStoredValue value, out string error)
    {
        error = string.Empty;

        if (!configured)
        {
            value = PolicyStoredValue.Unconfigured();
            return true;
        }

        try
        {
            switch (item.Definition.Type)
            {
                case "main":
                    if (TryReadBool(input, out var boolValue))
                    {
                        value = PolicyStoredValue.Configured(boolValue ? "true" : "false");
                        return true;
                    }

                    error = "Expected true/false value.";
                    break;

                case "int":
                case "int-enum":
                    if (TryReadInt(input, out var intValue))
                    {
                        value = PolicyStoredValue.Configured(intValue.ToString());
                        return true;
                    }

                    error = "Expected integer value.";
                    break;

                case "string-enum":
                case "string":
                    value = PolicyStoredValue.Configured(JsonSerializer.Serialize((input?.ToString() ?? string.Empty).Trim()));
                    return true;

                case "list":
                    var text = input?.ToString() ?? string.Empty;
                    var list = text
                        .Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                        .Select(x => x.Trim())
                        .Where(x => x.Length > 0)
                        .ToList();
                    value = PolicyStoredValue.Configured(JsonSerializer.Serialize(list));
                    return true;

                case "dict":
                    var json = (input?.ToString() ?? string.Empty).Trim();
                    if (json.Length == 0)
                    {
                        error = "JSON dictionary is empty.";
                        break;
                    }

                    using (JsonDocument.Parse(json))
                    {
                        value = PolicyStoredValue.Configured(json);
                        return true;
                    }

                default:
                    value = PolicyStoredValue.Configured(JsonSerializer.Serialize(input?.ToString() ?? string.Empty));
                    return true;
            }
        }
        catch (Exception ex)
        {
            error = ex.Message;
        }

        value = PolicyStoredValue.Unconfigured();
        return false;
    }

    public string ToEditorText(PolicyCatalogItem item, PolicyStoredValue value)
    {
        if (!value.IsConfigured || string.IsNullOrWhiteSpace(value.JsonValue))
        {
            return string.Empty;
        }

        try
        {
            switch (item.Definition.Type)
            {
                case "main":
                case "int":
                case "int-enum":
                    return value.JsonValue;

                case "list":
                    var list = JsonSerializer.Deserialize<List<string>>(value.JsonValue, JsonDefaults.SerializerOptions) ?? [];
                    return string.Join(Environment.NewLine, list);

                case "dict":
                    return PrettyJson(value.JsonValue);

                default:
                    var asString = JsonSerializer.Deserialize<string>(value.JsonValue, JsonDefaults.SerializerOptions);
                    return asString ?? string.Empty;
            }
        }
        catch
        {
            return value.JsonValue;
        }
    }

    public bool ReadBoolForEditor(PolicyStoredValue value)
    {
        return value.IsConfigured && string.Equals(value.JsonValue, "true", StringComparison.OrdinalIgnoreCase);
    }

    public int ReadIntForEditor(PolicyStoredValue value)
    {
        if (!value.IsConfigured)
        {
            return 0;
        }

        return int.TryParse(value.JsonValue, out var parsed) ? parsed : 0;
    }

    private static bool TryReadBool(object? input, out bool value)
    {
        switch (input)
        {
            case bool b:
                value = b;
                return true;
            default:
                return bool.TryParse(input?.ToString(), out value);
        }
    }

    private static bool TryReadInt(object? input, out int value)
    {
        if (input is int i)
        {
            value = i;
            return true;
        }

        return int.TryParse(input?.ToString(), out value);
    }

    private static string PrettyJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            return JsonSerializer.Serialize(doc.RootElement, JsonDefaults.SerializerOptions);
        }
        catch
        {
            return json;
        }
    }
}
