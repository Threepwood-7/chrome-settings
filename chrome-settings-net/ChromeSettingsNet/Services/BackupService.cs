using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.Services;

public sealed class BackupService
{
    private readonly AppPathsService _paths;
    private readonly RegistryPolicyService _registryPolicyService;

    public BackupService(AppPathsService paths, RegistryPolicyService registryPolicyService)
    {
        _paths = paths;
        _registryPolicyService = registryPolicyService;
    }

    public string CreateBackup(
        PolicyHiveTarget target,
        IEnumerable<(PolicyCatalogItem Item, PolicyStoredValue Value)> beforeValues,
        EnvOperation? envBeforeToAfter)
    {
        var patch = _registryPolicyService.BuildRegPatch(target, beforeValues, envBeforeToAfter is null
            ? null
            : new EnvOperation
            {
                VariableName = envBeforeToAfter.VariableName,
                Target = envBeforeToAfter.Target,
                AfterValue = envBeforeToAfter.BeforeValue
            });

        var path = _paths.BuildBackupFilePath();
        File.WriteAllText(path, patch);
        return path;
    }

    public void ExportReg(
        string outputPath,
        PolicyHiveTarget target,
        IEnumerable<(PolicyCatalogItem Item, PolicyStoredValue Value)> values,
        EnvOperation? envOperation)
    {
        var patch = _registryPolicyService.BuildRegPatch(target, values, envOperation);
        File.WriteAllText(outputPath, patch);
    }
}
