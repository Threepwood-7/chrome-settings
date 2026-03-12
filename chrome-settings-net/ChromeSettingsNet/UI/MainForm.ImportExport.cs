using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private void ExportPreset()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            FileName = "chrome-settings-preset.json",
            InitialDirectory = _services.Paths.PresetsRoot
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        SaveSelectedPolicyDraft();
        var preset = new AppPreset
        {
            TargetHive = GetSelectedHiveTarget(),
            CommandLineValue = _txtCmdDraft.Text,
            PolicyDrafts = _drafts.Values.ToDictionary(x => x.Name, x => x.DraftValue, StringComparer.OrdinalIgnoreCase)
        };

        _services.Presets.SavePreset(dialog.FileName, preset);
        SetStatus($"Preset exported: {dialog.FileName}");
    }

    private void ImportPreset()
    {
        using var dialog = new OpenFileDialog
        {
            Filter = "JSON files (*.json)|*.json",
            InitialDirectory = _services.Paths.PresetsRoot
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        try
        {
            var preset = _services.Presets.LoadPreset(dialog.FileName);
            _cmbHiveTarget.SelectedItem = preset.TargetHive;
            _txtCmdDraft.Text = preset.CommandLineValue ?? string.Empty;

            foreach (var (policyName, value) in preset.PolicyDrafts)
            {
                if (_drafts.TryGetValue(policyName, out var draft))
                {
                    draft.DraftValue = value;
                }
            }

            ReloadPolicyGrid();
            RefreshSelectedEditor();
            ValidateCommandLine();
            SyncPolicyPresetSelection();
            SetStatus($"Preset imported: {dialog.FileName}");
        }
        catch (Exception ex)
        {
            ShowError($"Import failed: {ex.Message}");
        }
    }

    private void ExportReg()
    {
        using var dialog = new SaveFileDialog
        {
            Filter = "REG files (*.reg)|*.reg",
            FileName = $"chrome-policies-export-{DateTime.Now:yyyyMMdd_HHmmss}.reg"
        };
        if (dialog.ShowDialog(this) != DialogResult.OK)
        {
            return;
        }

        SaveSelectedPolicyDraft();
        var changed = _drafts.Values.Where(d => d.IsChanged).ToList();
        var source = changed.Count > 0 ? changed : _drafts.Values.Where(d => d.DraftValue.IsConfigured).ToList();
        var values = source.Select(s => (s.CatalogItem, s.DraftValue)).ToList();
        var validation = ValidateCommandLine();

        EnvOperation? env = null;
        if (!string.Equals(validation.NormalizedValue, _currentUserCmdValue, StringComparison.Ordinal))
        {
            env = _services.CommandLine.BuildUserOperation(validation.NormalizedValue);
        }

        _services.Backups.ExportReg(dialog.FileName, GetSelectedHiveTarget(), values, env);
        SetStatus($"REG exported: {dialog.FileName}");
    }
}



