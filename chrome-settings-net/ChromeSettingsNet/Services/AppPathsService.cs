namespace ChromeSettingsNet.Services;

public sealed class AppPathsService
{
    public const string AppFolderName = "ChromeSettingsNet";

    public string AppDataRoot { get; }

    public string DataRoot { get; }

    public string BackupsRoot { get; }

    public string HistoryFile { get; }

    public string PolicyCatalogPath { get; }

    public string SwitchCatalogPath { get; }

    public string CategoryOverridesPath { get; }

    public string BuiltinPresetsPath { get; }

    public string BuiltinCommandLinePresetsPath { get; }

    public string PresetsRoot { get; }

    public AppPathsService()
    {
        AppDataRoot = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppFolderName);
        DataRoot = Path.Combine(AppDataRoot, "Data");
        BackupsRoot = Path.Combine(AppDataRoot, "Backups");
        PresetsRoot = Path.Combine(AppDataRoot, "Presets");
        HistoryFile = Path.Combine(AppDataRoot, "history.json");
        PolicyCatalogPath = Path.Combine(DataRoot, "policy-catalog.snapshot.json");
        SwitchCatalogPath = Path.Combine(DataRoot, "switch-catalog.snapshot.json");
        CategoryOverridesPath = Path.Combine(DataRoot, "category-overrides.json");
        BuiltinPresetsPath = Path.Combine(DataRoot, "builtin-presets.json");
        BuiltinCommandLinePresetsPath = Path.Combine(DataRoot, "builtin-commandline-presets.json");
    }

    public void EnsureInitialized()
    {
        Directory.CreateDirectory(AppDataRoot);
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(BackupsRoot);
        Directory.CreateDirectory(PresetsRoot);

        CopyBundledIfMissing("policy-catalog.snapshot.json", PolicyCatalogPath);
        CopyBundledIfMissing("switch-catalog.snapshot.json", SwitchCatalogPath);
        CopyBundledIfMissing("category-overrides.json", CategoryOverridesPath);
        CopyBundledIfDifferent("builtin-presets.json", BuiltinPresetsPath);
        CopyBundledIfDifferent("builtin-commandline-presets.json", BuiltinCommandLinePresetsPath);
    }

    public string BuildBackupFilePath()
    {
        var file = $"backup_{DateTime.UtcNow:yyyyMMdd_HHmmss_fff}.reg";
        return Path.Combine(BackupsRoot, file);
    }

    private static void CopyBundledIfMissing(string fileName, string destination)
    {
        if (File.Exists(destination))
        {
            return;
        }

        var bundled = Path.Combine(AppContext.BaseDirectory, "Data", fileName);
        if (File.Exists(bundled))
        {
            File.Copy(bundled, destination, overwrite: false);
        }
    }

    private static void CopyBundledIfDifferent(string fileName, string destination)
    {
        var bundled = Path.Combine(AppContext.BaseDirectory, "Data", fileName);
        if (!File.Exists(bundled))
        {
            return;
        }

        if (File.Exists(destination))
        {
            var bundledText = File.ReadAllText(bundled);
            var existingText = File.ReadAllText(destination);
            if (string.Equals(bundledText, existingText, StringComparison.Ordinal))
            {
                return;
            }
        }

        File.Copy(bundled, destination, overwrite: true);
    }
}
