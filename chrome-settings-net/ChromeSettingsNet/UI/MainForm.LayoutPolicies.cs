using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private Control BuildPoliciesTabContent()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        root.Controls.Add(BuildPolicyActionsPanel(), 0, 0);

        var split = new SplitContainer
        {
            Dock = DockStyle.Fill,
            Orientation = Orientation.Vertical,
            SplitterDistance = 760
        };
        root.Controls.Add(split, 0, 1);

        var left = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1
        };
        left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        split.Panel1.Controls.Add(left);

        var filters = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true
        };
        filters.Controls.Add(new Label { AutoSize = true, Text = "Search:" });
        _txtSearch = new TextBox { Width = 240 };
        filters.Controls.Add(_txtSearch);
        filters.Controls.Add(new Label { AutoSize = true, Text = "Category:" });
        _cmbCategory = new ComboBox { Width = 180, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbCategory.Items.Add("All");
        _cmbCategory.Items.AddRange(Enum.GetNames<PolicyCategory>());
        _cmbCategory.SelectedIndex = 0;
        filters.Controls.Add(_cmbCategory);
        _chkWindowsOnly = new CheckBox { AutoSize = true, Checked = true, Text = "Windows-first filter" };
        _chkConfiguredOnly = new CheckBox { AutoSize = true, Text = "Configured only" };
        _chkChangedOnly = new CheckBox { AutoSize = true, Text = "Changed only" };
        filters.Controls.Add(_chkWindowsOnly);
        filters.Controls.Add(_chkConfiguredOnly);
        filters.Controls.Add(_chkChangedOnly);
        left.Controls.Add(filters, 0, 0);

        _dgvPolicies = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        _dgvPolicies.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", Width = 230 });
        _dgvPolicies.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Category", Width = 110 });
        _dgvPolicies.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Type", Width = 100 });
        _dgvPolicies.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Windows", Width = 70 });
        _dgvPolicies.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Current", Width = 200 });
        _dgvPolicies.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Draft", Width = 200 });
        _dgvPolicies.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Changed", Width = 70 });
        left.Controls.Add(_dgvPolicies, 0, 1);

        var right = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 11,
            ColumnCount = 1
        };
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 160));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
        right.RowStyles.Add(new RowStyle(SizeType.Absolute, 120));
        right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        right.RowStyles.Add(new RowStyle(SizeType.AutoSize));

        _lblPolicyName = new Label { AutoSize = true, Text = "Policy: <none>" };
        _lblPolicyType = new Label { AutoSize = true, Text = "Type: n/a" };
        right.Controls.Add(_lblPolicyName, 0, 0);
        right.Controls.Add(_lblPolicyType, 0, 1);
        _txtPolicyDescription = new TextBox
        {
            Dock = DockStyle.Fill,
            ReadOnly = true,
            Multiline = true,
            ScrollBars = ScrollBars.Vertical
        };
        right.Controls.Add(_txtPolicyDescription, 0, 3);
        _chkPolicyConfigured = new CheckBox { AutoSize = true, Text = "Configured" };
        right.Controls.Add(_chkPolicyConfigured, 0, 4);
        _lblEditorError = new Label { AutoSize = true, ForeColor = Color.DarkRed, Text = " " };
        right.Controls.Add(_lblEditorError, 0, 5);

        _chkBoolValue = new CheckBox { Text = "Enabled", AutoSize = true, Visible = false };
        _numIntValue = new NumericUpDown { Visible = false, Minimum = -2147483648, Maximum = 2147483647, Width = 180 };
        _cmbEnumValue = new ComboBox { Visible = false, Width = 360, DropDownStyle = ComboBoxStyle.DropDownList };
        _txtStringValue = new TextBox { Visible = false, Width = 420 };
        _txtListValue = new TextBox { Visible = false, Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical };
        _txtJsonValue = new TextBox { Visible = false, Multiline = true, Dock = DockStyle.Fill, ScrollBars = ScrollBars.Vertical, Font = new Font(FontFamily.GenericMonospace, 9f) };

        right.Controls.Add(_chkBoolValue, 0, 6);
        right.Controls.Add(_numIntValue, 0, 6);
        right.Controls.Add(_cmbEnumValue, 0, 6);
        right.Controls.Add(_txtStringValue, 0, 6);
        right.Controls.Add(_txtListValue, 0, 7);
        right.Controls.Add(_txtJsonValue, 0, 8);

        var editorButtons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = true };
        editorButtons.Controls.Add(MakeButton("Save Draft", (_, _) => SaveSelectedPolicyDraft()));
        editorButtons.Controls.Add(MakeButton("Reset to System", (_, _) => ResetSelectedPolicyToSystem()));
        editorButtons.Controls.Add(MakeButton("Reset to Default", (_, _) => ResetSelectedPolicyToDefault()));
        right.Controls.Add(editorButtons, 0, 10);

        split.Panel2.Controls.Add(right);
        return root;
    }

    private Control BuildPolicyActionsPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight,
            Margin = new Padding(0, 0, 0, 6)
        };

        panel.Controls.Add(new Label { AutoSize = true, Text = "Target hive:" });

        _cmbHiveTarget = new ComboBox { Width = 150, DropDownStyle = ComboBoxStyle.DropDownList };
        _cmbHiveTarget.Items.AddRange([PolicyHiveTarget.CurrentUser, PolicyHiveTarget.LocalMachine]);
        _cmbHiveTarget.SelectedItem = PolicyHiveTarget.CurrentUser;
        panel.Controls.Add(_cmbHiveTarget);

        panel.Controls.Add(new Label { AutoSize = true, Text = "Privacy level:" });
        _cmbPolicyPreset = new ComboBox { Width = 220, DropDownStyle = ComboBoxStyle.DropDownList };
        panel.Controls.Add(_cmbPolicyPreset);
        _btnResetPolicyPreset = MakeButton("Reset Privacy Policies", (_, _) => ResetManagedPolicyPresets());
        panel.Controls.Add(_btnResetPolicyPreset);
        _btnPolicyPresetDetails = MakeButton("View Preset Details", (_, _) => ShowPresetDetails());
        panel.Controls.Add(_btnPolicyPresetDetails);

        panel.Controls.Add(MakeButton("Apply", async (_, _) => await ApplyPendingChangesAsync()));
        panel.Controls.Add(MakeButton("Undo", async (_, _) => await UndoAsync()));
        panel.Controls.Add(MakeButton("Redo", async (_, _) => await RedoAsync()));
        panel.Controls.Add(MakeButton("Import JSON", (_, _) => ImportPreset()));
        panel.Controls.Add(MakeButton("Export JSON", (_, _) => ExportPreset()));
        panel.Controls.Add(MakeButton("Export REG", (_, _) => ExportReg()));

        return panel;
    }
}
