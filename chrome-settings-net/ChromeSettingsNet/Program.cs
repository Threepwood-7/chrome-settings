using ChromeSettingsNet.Services;
using ChromeSettingsNet.UI;

namespace ChromeSettingsNet;

internal static class Program
{
    [STAThread]
    static void Main()
    {
        ApplicationConfiguration.Initialize();

        var elevation = new AdminElevationService();
        if (!elevation.IsRunningAsAdministrator())
        {
            var answer = MessageBox.Show(
                "This app requires administrator rights by design. Restart elevated now?",
                "Administrator Required",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning);

            if (answer == DialogResult.Yes)
            {
                if (elevation.RestartElevated())
                {
                    return;
                }

                MessageBox.Show("Elevation failed. Run the application as administrator manually.", "Elevation Failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            return;
        }

        var paths = new AppPathsService();
        paths.EnsureInitialized();

        var registryPolicies = new RegistryPolicyService();
        var services = new AppServices
        {
            Paths = paths,
            Categorizer = new PolicyCategorizer(paths.CategoryOverridesPath),
            Catalog = new PolicyCatalogService(paths, new PolicyCategorizer(paths.CategoryOverridesPath)),
            RegistryPolicies = registryPolicies,
            PolicyValues = new PolicyValueService(),
            CommandLine = new CommandLineService(paths),
            History = new HistoryService(paths),
            ChromeVersion = new ChromeVersionService(),
            Presets = new PresetService(paths),
            Backups = new BackupService(paths, registryPolicies)
        };

        Application.Run(new MainForm(services));
    }
}
