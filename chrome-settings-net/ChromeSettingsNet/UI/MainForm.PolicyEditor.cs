using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private void ReloadPolicyGrid()
    {
        _dgvPolicies.Rows.Clear();

        var query = (_txtSearch.Text ?? string.Empty).Trim();
        var selectedCategory = _cmbCategory.SelectedItem?.ToString() ?? "All";
        var filtered = _drafts.Values.AsEnumerable();

        if (!string.IsNullOrWhiteSpace(query))
        {
            filtered = filtered.Where(d =>
                d.Name.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                d.CatalogItem.Definition.Caption.Contains(query, StringComparison.OrdinalIgnoreCase));
        }

        if (!selectedCategory.Equals("All", StringComparison.OrdinalIgnoreCase) && Enum.TryParse<PolicyCategory>(selectedCategory, out var category))
        {
            filtered = filtered.Where(d => d.CatalogItem.Category == category);
        }

        if (_chkWindowsOnly.Checked)
        {
            filtered = filtered.Where(d => d.CatalogItem.AppliesToWindows);
        }

        if (_chkConfiguredOnly.Checked)
        {
            filtered = filtered.Where(d => d.DraftValue.IsConfigured);
        }

        if (_chkChangedOnly.Checked)
        {
            filtered = filtered.Where(d => d.IsChanged);
        }

        foreach (var draft in filtered.OrderBy(d => d.CatalogItem.Category).ThenBy(d => d.Name, StringComparer.OrdinalIgnoreCase))
        {
            var row = new DataGridViewRow();
            row.CreateCells(
                _dgvPolicies,
                draft.Name,
                draft.CatalogItem.Category.ToString(),
                draft.CatalogItem.Definition.Type,
                draft.CatalogItem.AppliesToWindows,
                draft.CurrentValue.ToDisplayText(draft.CatalogItem.Definition.Type),
                draft.DraftValue.ToDisplayText(draft.CatalogItem.Definition.Type),
                draft.IsChanged);
            row.Tag = draft.Name;
            _dgvPolicies.Rows.Add(row);
        }

        if (_selectedPolicyName is not null)
        {
            foreach (DataGridViewRow row in _dgvPolicies.Rows)
            {
                if (string.Equals(row.Tag?.ToString(), _selectedPolicyName, StringComparison.OrdinalIgnoreCase))
                {
                    row.Selected = true;
                    break;
                }
            }
        }
    }

    private void OnPolicySelectionChanged()
    {
        if (_dgvPolicies.SelectedRows.Count == 0)
        {
            return;
        }

        var name = _dgvPolicies.SelectedRows[0].Tag?.ToString();
        if (string.IsNullOrWhiteSpace(name) || !_drafts.ContainsKey(name))
        {
            return;
        }

        _selectedPolicyName = name;
        RefreshSelectedEditor();
    }

    private void RefreshSelectedEditor()
    {
        if (_selectedPolicyName is null || !_drafts.TryGetValue(_selectedPolicyName, out var selected))
        {
            _lblPolicyName.Text = "Policy: <none>";
            _lblPolicyType.Text = "Type: n/a";
            _txtPolicyDescription.Text = string.Empty;
            SetEditorVisibility(null);
            return;
        }

        _lblPolicyName.Text = $"Policy: {selected.Name}";
        _lblPolicyType.Text = $"Type: {selected.CatalogItem.Definition.Type} | Category: {selected.CatalogItem.Category} | Windows: {selected.CatalogItem.AppliesToWindows}";
        _txtPolicyDescription.Text = selected.CatalogItem.Definition.Description;
        _chkPolicyConfigured.Checked = selected.DraftValue.IsConfigured;
        _lblEditorError.Text = " ";
        PopulateEditorControl(selected);
    }

    private void PopulateEditorControl(PolicyDraftItem selected)
    {
        SetEditorVisibility(selected);
        if (!selected.DraftValue.IsConfigured)
        {
            return;
        }

        var type = selected.CatalogItem.Definition.Type;
        if ((type is "int-enum" or "string-enum") && selected.CatalogItem.EnumOptions.Count > 0)
        {
            var currentJson = selected.DraftValue.JsonValue;
            for (var i = 0; i < _cmbEnumValue.Items.Count; i++)
            {
                if (_cmbEnumValue.Items[i] is EnumComboItem option && string.Equals(option.JsonValue, currentJson, StringComparison.Ordinal))
                {
                    _cmbEnumValue.SelectedIndex = i;
                    break;
                }
            }

            return;
        }

        switch (type)
        {
            case "main":
                _chkBoolValue.Checked = _services.PolicyValues.ReadBoolForEditor(selected.DraftValue);
                break;
            case "int":
                _numIntValue.Value = _services.PolicyValues.ReadIntForEditor(selected.DraftValue);
                break;
            case "string":
                _txtStringValue.Text = _services.PolicyValues.ToEditorText(selected.CatalogItem, selected.DraftValue);
                break;
            case "list":
                _txtListValue.Text = _services.PolicyValues.ToEditorText(selected.CatalogItem, selected.DraftValue);
                break;
            case "dict":
                _txtJsonValue.Text = _services.PolicyValues.ToEditorText(selected.CatalogItem, selected.DraftValue);
                break;
            default:
                _txtStringValue.Text = _services.PolicyValues.ToEditorText(selected.CatalogItem, selected.DraftValue);
                break;
        }
    }

    private void SetEditorVisibility(PolicyDraftItem? selected)
    {
        _chkBoolValue.Visible = false;
        _numIntValue.Visible = false;
        _cmbEnumValue.Visible = false;
        _txtStringValue.Visible = false;
        _txtListValue.Visible = false;
        _txtJsonValue.Visible = false;

        if (selected is null)
        {
            return;
        }

        _cmbEnumValue.Items.Clear();
        _txtStringValue.Clear();
        _txtListValue.Clear();
        _txtJsonValue.Clear();

        var type = selected.CatalogItem.Definition.Type;
        if ((type is "int-enum" or "string-enum") && selected.CatalogItem.EnumOptions.Count > 0)
        {
            _cmbEnumValue.Visible = true;
            foreach (var option in selected.CatalogItem.EnumOptions)
            {
                _cmbEnumValue.Items.Add(new EnumComboItem(option.Label, option.JsonValue));
            }

            if (_cmbEnumValue.Items.Count > 0)
            {
                _cmbEnumValue.SelectedIndex = 0;
            }

            return;
        }

        switch (type)
        {
            case "main":
                _chkBoolValue.Visible = true;
                break;
            case "int":
                _numIntValue.Visible = true;
                break;
            case "list":
                _txtListValue.Visible = true;
                break;
            case "dict":
                _txtJsonValue.Visible = true;
                break;
            default:
                _txtStringValue.Visible = true;
                break;
        }
    }

    private void SaveSelectedPolicyDraft()
    {
        if (_selectedPolicyName is null || !_drafts.TryGetValue(_selectedPolicyName, out var selected))
        {
            return;
        }

        object? input = null;
        var configured = _chkPolicyConfigured.Checked;

        if ((selected.CatalogItem.Definition.Type is "int-enum" or "string-enum") && selected.CatalogItem.EnumOptions.Count > 0)
        {
            if (_cmbEnumValue.SelectedItem is not EnumComboItem enumValue)
            {
                _lblEditorError.Text = "Select an enum value.";
                return;
            }

            selected.DraftValue = configured
                ? PolicyStoredValue.Configured(enumValue.JsonValue)
                : PolicyStoredValue.Unconfigured();
            _lblEditorError.Text = "Saved draft.";
            ReloadPolicyGrid();
            return;
        }

        if (_chkBoolValue.Visible)
        {
            input = _chkBoolValue.Checked;
        }
        else if (_numIntValue.Visible)
        {
            input = decimal.ToInt32(_numIntValue.Value);
        }
        else if (_txtStringValue.Visible)
        {
            input = _txtStringValue.Text;
        }
        else if (_txtListValue.Visible)
        {
            input = _txtListValue.Text;
        }
        else if (_txtJsonValue.Visible)
        {
            input = _txtJsonValue.Text;
        }

        if (!_services.PolicyValues.TryCreateStoredValue(selected.CatalogItem, configured, input, out var parsed, out var error))
        {
            _lblEditorError.Text = error;
            return;
        }

        selected.DraftValue = parsed;
        _lblEditorError.Text = "Saved draft.";
        ReloadPolicyGrid();
    }

    private void ResetSelectedPolicyToSystem()
    {
        if (_selectedPolicyName is null || !_drafts.TryGetValue(_selectedPolicyName, out var selected))
        {
            return;
        }

        selected.DraftValue = selected.CurrentValue;
        RefreshSelectedEditor();
        ReloadPolicyGrid();
    }

    private void ResetSelectedPolicyToDefault()
    {
        if (_selectedPolicyName is null || !_drafts.TryGetValue(_selectedPolicyName, out var selected))
        {
            return;
        }

        selected.DraftValue = PolicyStoredValue.Unconfigured();
        _chkPolicyConfigured.Checked = false;
        RefreshSelectedEditor();
        ReloadPolicyGrid();
    }
}



