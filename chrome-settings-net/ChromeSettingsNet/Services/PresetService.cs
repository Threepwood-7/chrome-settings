using System.Text.Json;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class PresetService
{
    private readonly AppPathsService _paths;

    public PresetService(AppPathsService paths)
    {
        _paths = paths;
    }

    public void SavePreset(string path, AppPreset preset)
    {
        var json = JsonSerializer.Serialize(preset, JsonDefaults.SerializerOptions);
        File.WriteAllText(path, json);
    }

    public AppPreset LoadPreset(string path)
    {
        var json = File.ReadAllText(path);
        return JsonSerializer.Deserialize<AppPreset>(json, JsonDefaults.SerializerOptions) ?? new AppPreset();
    }

    public (IReadOnlyList<BuiltinPresetDefinition> Presets, string? Error) LoadBuiltinPresets()
    {
        if (!File.Exists(_paths.BuiltinPresetsPath))
        {
            return ([], $"Built-in preset file not found: {_paths.BuiltinPresetsPath}");
        }

        try
        {
            var json = File.ReadAllText(_paths.BuiltinPresetsPath);
            var root = JsonSerializer.Deserialize<BuiltinPresetCatalog>(json, JsonDefaults.SerializerOptions)
                       ?? new BuiltinPresetCatalog();

            var list = root.Presets
                .Where(p => !string.IsNullOrWhiteSpace(p.Id) && !string.IsNullOrWhiteSpace(p.Name))
                .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return (list, null);
        }
        catch (Exception ex)
        {
            return ([], $"Failed to load built-in presets: {ex.Message}");
        }
    }

    public (IReadOnlyList<BuiltinCommandLinePresetDefinition> Presets, string? Error) LoadBuiltinCommandLinePresets()
    {
        if (!File.Exists(_paths.BuiltinCommandLinePresetsPath))
        {
            return ([], $"Built-in command-line preset file not found: {_paths.BuiltinCommandLinePresetsPath}");
        }

        try
        {
            var json = File.ReadAllText(_paths.BuiltinCommandLinePresetsPath);
            var root = JsonSerializer.Deserialize<BuiltinCommandLinePresetCatalog>(json, JsonDefaults.SerializerOptions)
                       ?? new BuiltinCommandLinePresetCatalog();

            var list = root.Presets
                .Where(p => !string.IsNullOrWhiteSpace(p.Id) && !string.IsNullOrWhiteSpace(p.Name))
                .Where(p => string.Equals(p.Action, "add", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(p.Action, "remove", StringComparison.OrdinalIgnoreCase))
                .GroupBy(p => p.Id, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.First())
                .OrderBy(p => p.Name, StringComparer.OrdinalIgnoreCase)
                .ToList();

            return (list, null);
        }
        catch (Exception ex)
        {
            return ([], $"Failed to load built-in command-line presets: {ex.Message}");
        }
    }
}
