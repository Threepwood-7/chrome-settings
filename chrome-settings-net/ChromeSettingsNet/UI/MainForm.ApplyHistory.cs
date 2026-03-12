using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private async Task ApplyPendingChangesAsync()
    {
        try
        {
            SaveSelectedPolicyDraft();
            var validation = ValidateCommandLine();
            if (validation.ParseErrors.Count > 0)
            {
                ShowError("Fix command-line parse errors before applying.");
                return;
            }

            var changeSet = BuildPendingChangeSet(validation);
            if (changeSet.PolicyOperations.Count == 0 && changeSet.EnvironmentOperation is null)
            {
                SetStatus("No pending changes.");
                return;
            }

            var backupPath = _services.Backups.CreateBackup(
                changeSet.TargetHive,
                changeSet.PolicyOperations.Select(o => (_drafts[o.PolicyName].CatalogItem, o.BeforeValue)),
                changeSet.EnvironmentOperation);

            await ApplyChangeSetToSystemAsync(changeSet);
            var inverse = BuildInverseChangeSet(changeSet);
            var entry = new HistoryEntry
            {
                Id = Guid.NewGuid().ToString("N"),
                TimestampUtc = DateTimeOffset.UtcNow,
                Forward = changeSet,
                Inverse = inverse,
                BackupPath = backupPath,
                Result = "Applied"
            };

            _services.History.Push(entry);
            ApplyChangeSetToInMemoryState(changeSet);
            RefreshHistoryGrid();
            LoadEnvironmentValues();
            ValidateCommandLine();
            ReloadPolicyGrid();
            RefreshSelectedEditor();
            SyncPolicyPresetSelection();
            SetStatus($"Applied: {changeSet.PolicyOperations.Count} policy ops{(changeSet.EnvironmentOperation is null ? string.Empty : " + env")}. Backup: {backupPath}");
        }
        catch (Exception ex)
        {
            ShowError($"Apply failed: {ex.Message}");
        }
    }

    private async Task UndoAsync()
    {
        try
        {
            if (!_services.History.TryUndo(out var entry) || entry is null)
            {
                SetStatus("Nothing to undo.");
                return;
            }

            await ApplyChangeSetToSystemAsync(entry.Inverse);
            ApplyChangeSetToInMemoryState(entry.Inverse);
            RefreshHistoryGrid();
            LoadEnvironmentValues();
            ValidateCommandLine();
            ReloadPolicyGrid();
            RefreshSelectedEditor();
            SyncPolicyPresetSelection();
            SetStatus($"Undone entry {entry.Id[..8]}.");
        }
        catch (Exception ex)
        {
            ShowError($"Undo failed: {ex.Message}");
        }
    }

    private async Task RedoAsync()
    {
        try
        {
            if (!_services.History.TryRedo(out var entry) || entry is null)
            {
                SetStatus("Nothing to redo.");
                return;
            }

            await ApplyChangeSetToSystemAsync(entry.Forward);
            ApplyChangeSetToInMemoryState(entry.Forward);
            RefreshHistoryGrid();
            LoadEnvironmentValues();
            ValidateCommandLine();
            ReloadPolicyGrid();
            RefreshSelectedEditor();
            SyncPolicyPresetSelection();
            SetStatus($"Redone entry {entry.Id[..8]}.");
        }
        catch (Exception ex)
        {
            ShowError($"Redo failed: {ex.Message}");
        }
    }

    private ApplyChangeSet BuildPendingChangeSet(CmdlineValidationResult validation)
    {
        var target = GetSelectedHiveTarget();
        var policyOps = _drafts.Values
            .Where(d => d.IsChanged)
            .Select(d => new PolicyOperation
            {
                PolicyName = d.Name,
                Target = target,
                BeforeValue = d.CurrentValue,
                AfterValue = d.DraftValue
            })
            .ToList();

        EnvOperation? envOp = null;
        var normalized = validation.NormalizedValue;
        if (!string.Equals(normalized, _currentUserCmdValue, StringComparison.Ordinal))
        {
            envOp = _services.CommandLine.BuildUserOperation(normalized);
        }

        return new ApplyChangeSet
        {
            TargetHive = target,
            PolicyOperations = policyOps,
            EnvironmentOperation = envOp
        };
    }

    private static ApplyChangeSet BuildInverseChangeSet(ApplyChangeSet forward)
    {
        return new ApplyChangeSet
        {
            TargetHive = forward.TargetHive,
            PolicyOperations = forward.PolicyOperations
                .Select(o => new PolicyOperation
                {
                    PolicyName = o.PolicyName,
                    Target = o.Target,
                    BeforeValue = o.AfterValue,
                    AfterValue = o.BeforeValue
                })
                .ToList(),
            EnvironmentOperation = forward.EnvironmentOperation is null
                ? null
                : new EnvOperation
                {
                    VariableName = forward.EnvironmentOperation.VariableName,
                    BeforeValue = forward.EnvironmentOperation.AfterValue,
                    AfterValue = forward.EnvironmentOperation.BeforeValue,
                    Target = forward.EnvironmentOperation.Target
                }
        };
    }

    private async Task ApplyChangeSetToSystemAsync(ApplyChangeSet changeSet)
    {
        await Task.Yield();
        var catalogByName = _catalog
            .GroupBy(c => c.Definition.Name, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        foreach (var op in changeSet.PolicyOperations)
        {
            if (!catalogByName.TryGetValue(op.PolicyName, out var catalogItem))
            {
                continue;
            }

            _services.RegistryPolicies.ApplyPolicyState(op.Target, catalogItem, op.AfterValue);
        }

        if (changeSet.EnvironmentOperation is not null)
        {
            _services.CommandLine.ApplyOperation(changeSet.EnvironmentOperation);
        }
    }

    private void ApplyChangeSetToInMemoryState(ApplyChangeSet changeSet)
    {
        foreach (var op in changeSet.PolicyOperations)
        {
            if (!_drafts.TryGetValue(op.PolicyName, out var draft))
            {
                continue;
            }

            draft.CurrentValue = op.AfterValue;
            draft.DraftValue = op.AfterValue;
        }

        if (changeSet.EnvironmentOperation is not null)
        {
            _currentUserCmdValue = changeSet.EnvironmentOperation.AfterValue ?? string.Empty;
            _txtCmdDraft.Text = _currentUserCmdValue;
        }
    }

    private CmdlineValidationResult ValidateCommandLine()
    {
        var result = _services.CommandLine.Validate(_txtCmdDraft.Text, _chkCmdDeduplicate.Checked);
        _txtCmdNormalized.Text = result.NormalizedValue;
        _lstCmdWarnings.Items.Clear();

        foreach (var error in result.ParseErrors)
        {
            _lstCmdWarnings.Items.Add("Parse: " + error);
        }

        foreach (var warning in result.RiskySwitches)
        {
            _lstCmdWarnings.Items.Add("Risky: " + warning);
        }

        foreach (var unknown in result.UnknownSwitches)
        {
            _lstCmdWarnings.Items.Add("Unknown: " + unknown);
        }

        if (_lstCmdWarnings.Items.Count == 0)
        {
            _lstCmdWarnings.Items.Add("No warnings.");
        }

        SyncCommandLinePresetSelection(result);
        return result;
    }

    private void RefreshHistoryGrid()
    {
        _dgvHistory.Rows.Clear();
        foreach (var entry in _services.History.Entries.OrderByDescending(e => e.TimestampUtc))
        {
            _dgvHistory.Rows.Add(
                entry.TimestampUtc.ToString("u"),
                entry.Result,
                entry.Forward.PolicyOperations.Count,
                entry.BackupPath ?? string.Empty);
        }

        _lblHistoryPointer.Text = $"History pointer: {_services.History.GetPointerSummary()}";
    }
}



