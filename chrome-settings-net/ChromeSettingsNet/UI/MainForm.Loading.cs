using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private async Task InitializeAsync()
    {
        SetStatus("Loading catalog and system state...");
        await ReloadCatalogAndStateAsync();
        LoadBuiltinPresets();
        LoadBuiltinCommandLinePresets();
        await RefreshChromeVersionAsync();
        ValidateCommandLine();
        SyncPolicyPresetSelection();
        RefreshHistoryGrid();
        SetStatus("Ready");
    }

    private async Task ReloadCatalogAndStateAsync()
    {
        _catalog = _services.Catalog.LoadCatalog()
            .GroupBy(c => c.Definition.Name, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.First())
            .ToList();
        await ReloadSystemStateAsync(resetDrafts: true);
    }

    private async Task ReloadSystemStateAsync(bool resetDrafts = false)
    {
        await Task.Yield();
        var target = GetSelectedHiveTarget();
        var currentStates = _services.RegistryPolicies.ReadPolicyStates(target, _catalog);

        if (resetDrafts || _drafts.Count == 0)
        {
            _drafts = _catalog.ToDictionary(
                c => c.Definition.Name,
                c => new PolicyDraftItem
                {
                    Name = c.Definition.Name,
                    CatalogItem = c,
                    CurrentValue = currentStates.TryGetValue(c.Definition.Name, out var value) ? value : PolicyStoredValue.Unconfigured(),
                    DraftValue = currentStates.TryGetValue(c.Definition.Name, out var draft) ? draft : PolicyStoredValue.Unconfigured()
                },
                StringComparer.OrdinalIgnoreCase);
        }
        else
        {
            foreach (var item in _catalog)
            {
                if (!_drafts.TryGetValue(item.Definition.Name, out var draftItem))
                {
                    continue;
                }

                var current = currentStates.TryGetValue(item.Definition.Name, out var value)
                    ? value
                    : PolicyStoredValue.Unconfigured();
                draftItem.CurrentValue = current;
                if (!draftItem.IsChanged)
                {
                    draftItem.DraftValue = current;
                }
            }
        }

        LoadEnvironmentValues();
        ReloadPolicyGrid();
        RefreshSelectedEditor();
        SyncPolicyPresetSelection();
    }

    private async Task OnTargetHiveChangedAsync()
    {
        if (_drafts.Values.Any(d => d.IsChanged))
        {
            var answer = MessageBox.Show(
                "Switching target hive reloads system values and keeps only unchanged drafts. Continue?",
                "Reload target",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);
            if (answer != DialogResult.Yes)
            {
                return;
            }
        }

        await ReloadSystemStateAsync();
    }

    private void LoadEnvironmentValues()
    {
        var (process, user, machine) = _services.CommandLine.ReadDiagnostics();
        _txtEnvProcess.Text = process;
        _txtEnvUser.Text = user;
        _txtEnvMachine.Text = machine;
        _currentUserCmdValue = user;
        if (string.IsNullOrWhiteSpace(_txtCmdDraft.Text))
        {
            _txtCmdDraft.Text = user;
        }

        SyncCommandLinePresetSelection();
    }

    private async Task RefreshChromeVersionAsync()
    {
        SetStatus("Detecting Chrome version...");
        var info = await _services.ChromeVersion.DetectAsync();
        var latest = string.IsNullOrWhiteSpace(info.LatestStableVersion) ? "latest n/a" : $"latest {info.LatestStableVersion}";
        _lblChromeInfo.Text = $"Chrome: {info.InstalledVersion} ({info.Source}) | {latest} | checked {info.CheckedAtUtc:u}";
        if (!string.IsNullOrWhiteSpace(info.LagNote))
        {
            _lblChromeInfo.Text += $" | {info.LagNote}";
        }

        SetStatus("Chrome version refreshed.");
    }

    private async Task RefreshCatalogAsync()
    {
        try
        {
            await RunBusyOperationAsync(
                "Downloading latest Chrome policy catalog...",
                async () =>
                {
                    await _services.Catalog.RefreshCatalogAsync();
                    SetBusyStatus("Reloading policy catalog and app state...");
                    await ReloadCatalogAndStateAsync();
                },
                "Policy catalog refreshed.");
        }
        catch (Exception ex)
        {
            ShowError($"Catalog refresh failed: {ex.Message}");
        }
    }

    private async Task RefreshSwitchesAsync()
    {
        try
        {
            await RunBusyOperationAsync(
                "Downloading official Chromium switch sources...",
                async () =>
                {
                    await _services.CommandLine.RefreshSwitchSnapshotAsync();
                    SetBusyStatus("Reloading switch catalog and validating command line...");
                    ValidateCommandLine();
                },
                "Switch catalog refreshed.");
        }
        catch (Exception ex)
        {
            ShowError($"Switch refresh failed: {ex.Message}");
        }
    }
}



