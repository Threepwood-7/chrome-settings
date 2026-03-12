using System.Text;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private void LoadBuiltinPresets()
    {
        var (presets, error) = _services.Presets.LoadBuiltinPresets();

        _builtinPresets = presets;
        _builtinPresetsById = presets.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        _managedPolicyPresetKeys = presets
            .Where(p => IsSharedPrivacyLevelPresetId(p.Id))
            .SelectMany(p => p.Policies.Keys)
            .Where(key => !string.IsNullOrWhiteSpace(key))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        RebuildPolicyPresetControls();

        if (!string.IsNullOrWhiteSpace(error))
        {
            SetPolicyPresetControlsEnabled(false);
            ShowError(error);
            return;
        }

        var missingMessage = BuildMissingSharedPrivacyLevelsMessage(_builtinPresets.Select(p => p.Id));
        if (!string.IsNullOrWhiteSpace(missingMessage))
        {
            ShowError(missingMessage);
        }

        SetPolicyPresetControlsEnabled(_builtinPresets.Count > 0);
        SyncPolicyPresetSelection();
        SetStatus($"Loaded {_builtinPresets.Count} built-in presets.");
    }

    private void RebuildPolicyPresetControls()
    {
        SuspendPrivacyLevelSelectionEvents(() =>
        {
            _cmbPolicyPreset.Items.Clear();

            foreach (var preset in GetSharedPolicyPresets())
            {
                _cmbPolicyPreset.Items.Add(new PrivacyLevelComboItem(preset.Id, preset.Name));
            }

            _cmbPolicyPreset.SelectedIndex = -1;
        });
    }

    private void SetPolicyPresetControlsEnabled(bool enabled)
    {
        _cmbPolicyPreset.Enabled = enabled && _cmbPolicyPreset.Items.Count > 0;
        _btnResetPolicyPreset.Enabled = enabled;
        _btnPolicyPresetDetails.Enabled = _builtinPresets.Count > 0;
    }

    private void OnPolicyPresetSelectionChanged()
    {
        if (_suspendPrivacyLevelSelectionEvents ||
            _cmbPolicyPreset.SelectedItem is not PrivacyLevelComboItem selected)
        {
            return;
        }

        ApplyPolicyPresetById(selected.Id);
    }

    private void ApplyPolicyPresetById(string presetId)
    {
        if (!_builtinPresetsById.TryGetValue(presetId, out var preset))
        {
            ShowError($"Preset not found: {presetId}");
            return;
        }

        SaveSelectedPolicyDraft();
        var result = ApplyBuiltinPresetToDraft(preset, replaceManagedKeys: true);
        ReloadPolicyGrid();
        RefreshSelectedEditor();
        SyncPolicyPresetSelection();

        var missingSuffix = result.MissingPolicyCount == 0
            ? string.Empty
            : $" Missing keys: {string.Join(", ", result.MissingPolicyKeys.Take(5))}{(result.MissingPolicyCount > 5 ? "..." : string.Empty)}.";

        SetStatus($"Policy privacy level '{result.PresetName}' selected. Updated {result.AppliedPolicyCount} policies, skipped non-Windows {result.SkippedNonWindowsCount}, missing {result.MissingPolicyCount}.{missingSuffix}");
    }

    private void ResetManagedPolicyPresets()
    {
        SaveSelectedPolicyDraft();
        ClearManagedPolicyPresetDrafts();
        ReloadPolicyGrid();
        RefreshSelectedEditor();
        SyncPolicyPresetSelection();
        SetStatus("Policy privacy levels reset for managed policy keys.");
    }

    private BuiltinPresetApplyResult ApplyBuiltinPresetToDraft(BuiltinPresetDefinition preset, bool replaceManagedKeys)
    {
        var applied = 0;
        var skippedNonWindows = 0;
        var missing = new List<string>();

        if (replaceManagedKeys)
        {
            ClearManagedPolicyPresetDrafts();
        }

        if (preset.ResetAllPoliciesToUnconfigured && !replaceManagedKeys)
        {
            foreach (var draft in _drafts.Values)
            {
                draft.DraftValue = PolicyStoredValue.Unconfigured();
                applied += 1;
            }

            return new BuiltinPresetApplyResult
            {
                PresetId = preset.Id,
                PresetName = preset.Name,
                AppliedPolicyCount = applied,
                SkippedNonWindowsCount = 0,
                MissingPolicyKeys = []
            };
        }

        foreach (var (policyName, valueElement) in preset.Policies)
        {
            if (!_drafts.TryGetValue(policyName, out var draft))
            {
                missing.Add(policyName);
                continue;
            }

            if (!draft.CatalogItem.AppliesToWindows)
            {
                skippedNonWindows += 1;
                continue;
            }

            draft.DraftValue = BuildPolicyStoredValueFromPresetValue(valueElement);
            applied += 1;
        }

        return new BuiltinPresetApplyResult
        {
            PresetId = preset.Id,
            PresetName = preset.Name,
            AppliedPolicyCount = applied,
            SkippedNonWindowsCount = skippedNonWindows,
            MissingPolicyKeys = missing.OrderBy(x => x, StringComparer.OrdinalIgnoreCase).ToList()
        };
    }

    private void ClearManagedPolicyPresetDrafts()
    {
        foreach (var policyName in _managedPolicyPresetKeys)
        {
            if (_drafts.TryGetValue(policyName, out var draft))
            {
                draft.DraftValue = PolicyStoredValue.Unconfigured();
            }
        }
    }

    private void SyncPolicyPresetSelection()
    {
        var matchedPresetId = _builtinPresets
            .Where(p => IsSharedPrivacyLevelPresetId(p.Id))
            .OrderBy(p => GetSharedPrivacyLevelOrder(p.Id))
            .FirstOrDefault(MatchesManagedPolicyPreset)
            ?.Id;

        SuspendPrivacyLevelSelectionEvents(() => SelectPrivacyLevelComboItem(_cmbPolicyPreset, matchedPresetId));
    }

    private bool MatchesManagedPolicyPreset(BuiltinPresetDefinition preset)
    {
        foreach (var policyName in _managedPolicyPresetKeys)
        {
            var expected = preset.Policies.TryGetValue(policyName, out var expectedValue)
                ? BuildPolicyStoredValueFromPresetValue(expectedValue)
                : PolicyStoredValue.Unconfigured();
            var actual = _drafts.TryGetValue(policyName, out var draft)
                ? draft.DraftValue
                : PolicyStoredValue.Unconfigured();

            if (!expected.Equals(actual))
            {
                return false;
            }
        }

        return _managedPolicyPresetKeys.Count > 0;
    }

    private static PolicyStoredValue BuildPolicyStoredValueFromPresetValue(System.Text.Json.JsonElement valueElement)
    {
        return valueElement.ValueKind switch
        {
            System.Text.Json.JsonValueKind.Null or System.Text.Json.JsonValueKind.Undefined => PolicyStoredValue.Unconfigured(),
            _ => PolicyStoredValue.Configured(valueElement.GetRawText())
        };
    }

    private void ShowPresetDetails()
    {
        var text = BuildPresetDetailsText();

        if (_presetDetailsForm is not null && !_presetDetailsForm.IsDisposed)
        {
            _presetDetailsTextBox!.Text = text;
            _presetDetailsForm.Show();
            _presetDetailsForm.BringToFront();
            return;
        }

        _presetDetailsForm = new Form
        {
            Text = "Built-in Preset Details",
            Width = 920,
            Height = 700,
            StartPosition = FormStartPosition.CenterParent
        };

        _presetDetailsTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            Font = new Font(FontFamily.GenericMonospace, 9f),
            Text = text
        };

        _presetDetailsForm.Controls.Add(_presetDetailsTextBox);
        _presetDetailsForm.FormClosed += (_, _) =>
        {
            _presetDetailsForm = null;
            _presetDetailsTextBox = null;
        };

        _presetDetailsForm.Show(this);
    }

    private string BuildPresetDetailsText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Built-in Privacy Presets");
        sb.AppendLine("========================");
        sb.AppendLine();

        foreach (var preset in _builtinPresets.OrderBy(p => GetSharedPrivacyLevelOrder(p.Id)).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine($"Name: {preset.Name}");
            sb.AppendLine($"Id: {preset.Id}");
            sb.AppendLine($"Tier: {preset.Tier}");
            sb.AppendLine($"Includes risky tweaks: {preset.IncludesRisky}");
            sb.AppendLine($"Reset all policies to non-configured: {preset.ResetAllPoliciesToUnconfigured}");
            sb.AppendLine($"Description: {preset.Description}");
            sb.AppendLine("Policies:");

            if (preset.Policies.Count == 0)
            {
                sb.AppendLine("  (none)");
            }

            foreach (var (key, value) in preset.Policies.OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase))
            {
                sb.AppendLine($"  - {key} = {value.GetRawText()}");
            }

            sb.AppendLine("Command line (full replace):");
            sb.AppendLine("  " + string.Join(" ", preset.CommandLineFull));
            sb.AppendLine();
        }

        return sb.ToString();
    }
}
