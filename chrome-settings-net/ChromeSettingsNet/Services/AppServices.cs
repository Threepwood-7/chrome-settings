namespace ChromeSettingsNet.Services;

public sealed class AppServices
{
    public required AppPathsService Paths { get; init; }
    public required PolicyCategorizer Categorizer { get; init; }
    public required PolicyCatalogService Catalog { get; init; }
    public required RegistryPolicyService RegistryPolicies { get; init; }
    public required PolicyValueService PolicyValues { get; init; }
    public required CommandLineService CommandLine { get; init; }
    public required HistoryService History { get; init; }
    public required ChromeVersionService ChromeVersion { get; init; }
    public required PresetService Presets { get; init; }
    public required BackupService Backups { get; init; }
}
