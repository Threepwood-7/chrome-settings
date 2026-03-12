using System.Text;
using ChromeSettingsNet.Models;
using ChromeSettingsNet.Services;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private void LoadBuiltinCommandLinePresets()
    {
        var (presets, error) = _services.Presets.LoadBuiltinCommandLinePresets();

        _builtinCommandLinePresets = presets;
        _builtinCommandLinePresetsById = presets.ToDictionary(p => p.Id, StringComparer.OrdinalIgnoreCase);
        _managedCommandLinePresetArgs = presets
            .Where(p => IsSharedPrivacyLevelPresetId(p.Id))
            .SelectMany(p => p.Args)
            .Where(a => !string.IsNullOrWhiteSpace(a))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        RebuildCommandLinePresetControls();

        if (!string.IsNullOrWhiteSpace(error))
        {
            SetCommandLinePresetControlsEnabled(false);
            ShowError(error);
            return;
        }

        var missingMessage = BuildMissingSharedPrivacyLevelsMessage(_builtinCommandLinePresets.Select(p => p.Id));
        if (!string.IsNullOrWhiteSpace(missingMessage))
        {
            ShowError(missingMessage);
        }

        SetCommandLinePresetControlsEnabled(_builtinCommandLinePresets.Count > 0);
        SyncCommandLinePresetSelection();
    }

    private void RebuildCommandLinePresetControls()
    {
        SuspendPrivacyLevelSelectionEvents(() =>
        {
            _cmbCommandLinePreset.Items.Clear();

            foreach (var preset in GetSharedCommandLinePresets())
            {
                _cmbCommandLinePreset.Items.Add(new PrivacyLevelComboItem(preset.Id, preset.Name));
            }

            _cmbCommandLinePreset.SelectedIndex = -1;
        });
    }

    private void SetCommandLinePresetControlsEnabled(bool enabled)
    {
        _cmbCommandLinePreset.Enabled = enabled && _cmbCommandLinePreset.Items.Count > 0;
        _btnResetCommandLinePreset.Enabled = enabled;
        _btnCommandLinePresetDetails.Enabled = _builtinCommandLinePresets.Count > 0;
    }

    private void OnCommandLinePresetSelectionChanged()
    {
        if (_suspendPrivacyLevelSelectionEvents ||
            _cmbCommandLinePreset.SelectedItem is not PrivacyLevelComboItem selected)
        {
            return;
        }

        ApplyCommandLinePresetById(selected.Id);
    }

    private void ResetManagedCommandLinePresets()
    {
        if (!_builtinCommandLinePresetsById.TryGetValue("default", out var preset))
        {
            ShowError("Command-line reset preset not found: default");
            return;
        }

        var parseErrors = new List<string>();
        var tokens = CommandLineService.Tokenize(_txtCmdDraft.Text, parseErrors);
        var result = ApplyCommandLinePresetTokens(tokens, preset);

        _txtCmdDraft.Text = string.Join(" ", tokens);
        ValidateCommandLine();

        var parseSuffix = parseErrors.Count == 0 ? string.Empty : $" Parse warnings: {parseErrors.Count}.";
        SetStatus($"Command-line privacy level reset. Removed {result.Removed} managed args, missing for remove {result.MissingForRemove}.{parseSuffix}");
    }

    private void ApplyCommandLinePresetById(string presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId))
        {
            SetStatus("Command-line preset id is missing.");
            return;
        }

        if (!_builtinCommandLinePresetsById.TryGetValue(presetId, out var preset))
        {
            ShowError($"Command-line preset not found: {presetId}");
            return;
        }

        var parseErrors = new List<string>();
        var tokens = CommandLineService.Tokenize(_txtCmdDraft.Text, parseErrors);
        var result = ApplyCommandLinePresetTokens(tokens, preset);

        _txtCmdDraft.Text = string.Join(" ", tokens);
        ValidateCommandLine();

        var parseSuffix = parseErrors.Count == 0 ? string.Empty : $" Parse warnings: {parseErrors.Count}.";
        SetStatus($"Command-line privacy level '{result.PresetName}' selected. Added {result.Added}, removed {result.Removed}, already present {result.AlreadyPresent}.{parseSuffix}");
    }

    private CommandLinePresetApplyResult ApplyCommandLinePresetTokens(List<string> tokens, BuiltinCommandLinePresetDefinition preset)
    {
        var kept = new List<string>(tokens.Count);
        var removed = 0;

        foreach (var token in tokens)
        {
            if (_managedCommandLinePresetArgs.Contains(token))
            {
                removed += 1;
                continue;
            }

            kept.Add(token);
        }

        tokens.Clear();
        tokens.AddRange(kept);

        if (string.Equals(preset.Action, "remove", StringComparison.OrdinalIgnoreCase))
        {
            return new CommandLinePresetApplyResult
            {
                PresetId = preset.Id,
                PresetName = preset.Name,
                Removed = removed,
                MissingForRemove = Math.Max(0, _managedCommandLinePresetArgs.Count - removed)
            };
        }

        var existing = tokens.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var added = 0;
        var alreadyPresent = 0;

        foreach (var arg in preset.Args)
        {
            if (string.IsNullOrWhiteSpace(arg))
            {
                continue;
            }

            if (existing.Contains(arg))
            {
                alreadyPresent += 1;
                continue;
            }

            tokens.Add(arg);
            existing.Add(arg);
            added += 1;
        }

        return new CommandLinePresetApplyResult
        {
            PresetId = preset.Id,
            PresetName = preset.Name,
            Added = added,
            Removed = removed,
            AlreadyPresent = alreadyPresent
        };
    }

    private void SyncCommandLinePresetSelection(CmdlineValidationResult? validation = null)
    {
        var result = validation ?? _services.CommandLine.Validate(_txtCmdDraft.Text, _chkCmdDeduplicate.Checked);
        if (result.ParseErrors.Count > 0)
        {
            SuspendPrivacyLevelSelectionEvents(() => SelectPrivacyLevelComboItem(_cmbCommandLinePreset, null));
            return;
        }

        var managedArgs = result.Tokens
            .Where(token => _managedCommandLinePresetArgs.Contains(token))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var matchedPresetId = _builtinCommandLinePresets
            .Where(p => IsSharedPrivacyLevelPresetId(p.Id))
            .OrderBy(p => GetSharedPrivacyLevelOrder(p.Id))
            .FirstOrDefault(p => managedArgs.SetEquals(p.Args.Where(arg => !string.IsNullOrWhiteSpace(arg))))
            ?.Id;

        SuspendPrivacyLevelSelectionEvents(() => SelectPrivacyLevelComboItem(_cmbCommandLinePreset, matchedPresetId));
    }

    private void ShowCommandLinePresetDetails()
    {
        var text = BuildCommandLinePresetDetailsText();

        if (_commandLinePresetDetailsForm is not null && !_commandLinePresetDetailsForm.IsDisposed)
        {
            _commandLinePresetDetailsTextBox!.Text = text;
            _commandLinePresetDetailsForm.Show();
            _commandLinePresetDetailsForm.BringToFront();
            return;
        }

        _commandLinePresetDetailsForm = new Form
        {
            Text = "Built-in Command-line Preset Details",
            Width = 920,
            Height = 650,
            StartPosition = FormStartPosition.CenterParent
        };

        _commandLinePresetDetailsTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            Font = new Font(FontFamily.GenericMonospace, 9f),
            Text = text
        };

        _commandLinePresetDetailsForm.Controls.Add(_commandLinePresetDetailsTextBox);
        _commandLinePresetDetailsForm.FormClosed += (_, _) =>
        {
            _commandLinePresetDetailsForm = null;
            _commandLinePresetDetailsTextBox = null;
        };

        _commandLinePresetDetailsForm.Show(this);
    }

    private string BuildCommandLinePresetDetailsText()
    {
        var sb = new StringBuilder();
        sb.AppendLine("Built-in Command-line Presets");
        sb.AppendLine("============================");
        sb.AppendLine();

        foreach (var preset in _builtinCommandLinePresets.OrderBy(p => GetSharedPrivacyLevelOrder(p.Id)).ThenBy(p => p.Name, StringComparer.OrdinalIgnoreCase))
        {
            sb.AppendLine($"Name: {preset.Name}");
            sb.AppendLine($"Id: {preset.Id}");
            sb.AppendLine($"Tier: {preset.Tier}");
            sb.AppendLine($"Action: {preset.Action}");
            sb.AppendLine($"Includes risky tweaks: {preset.IncludesRisky}");
            sb.AppendLine($"Description: {preset.Description}");
            sb.AppendLine("Args:");

            if (preset.Args.Count == 0)
            {
                sb.AppendLine("  (none)");
            }
            else
            {
                foreach (var arg in preset.Args)
                {
                    sb.AppendLine($"  - {arg}");
                }
            }

            sb.AppendLine();
        }

        return sb.ToString();
    }
}
