namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private Control BuildCommandLineTabContent()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 11,
            ColumnCount = 2
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        root.Controls.Add(new Label { AutoSize = true, Text = "Process current:" }, 0, 0);
        _txtEnvProcess = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        root.Controls.Add(_txtEnvProcess, 1, 0);
        root.Controls.Add(new Label { AutoSize = true, Text = "User current:" }, 0, 1);
        _txtEnvUser = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        root.Controls.Add(_txtEnvUser, 1, 1);
        root.Controls.Add(new Label { AutoSize = true, Text = "Machine current:" }, 0, 2);
        _txtEnvMachine = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        root.Controls.Add(_txtEnvMachine, 1, 2);
        root.Controls.Add(new Label { AutoSize = true, Text = "Draft G_CHROME_CMDLINE_OPT:" }, 0, 3);
        _txtCmdDraft = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            Height = 90,
            ScrollBars = ScrollBars.Vertical
        };
        root.Controls.Add(_txtCmdDraft, 1, 3);

        var cmdActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        _chkCmdDeduplicate = new CheckBox { AutoSize = true, Text = "Deduplicate", Checked = false };
        cmdActions.Controls.Add(_chkCmdDeduplicate);
        cmdActions.Controls.Add(MakeButton("Validate", (_, _) => ValidateCommandLine()));
        cmdActions.Controls.Add(MakeButton("Load from user", (_, _) => _txtCmdDraft.Text = _txtEnvUser.Text));
        root.Controls.Add(cmdActions, 1, 4);

        root.Controls.Add(new Label { AutoSize = true, Text = "Normalized:" }, 0, 5);
        _txtCmdNormalized = new TextBox { Dock = DockStyle.Fill, ReadOnly = true };
        root.Controls.Add(_txtCmdNormalized, 1, 5);

        root.Controls.Add(new Label { AutoSize = true, Text = "Warnings / parse issues:" }, 0, 6);
        _lstCmdWarnings = new ListBox { Dock = DockStyle.Fill, Height = 180 };
        root.Controls.Add(_lstCmdWarnings, 1, 6);

        root.Controls.Add(new Label { AutoSize = true, Text = "Privacy level:" }, 0, 7);
        var presetActions = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true };
        _cmbCommandLinePreset = new ComboBox { Width = 320, DropDownStyle = ComboBoxStyle.DropDownList };
        _btnResetCommandLinePreset = MakeButton("Reset Privacy Args", (_, _) => ResetManagedCommandLinePresets());
        _btnCommandLinePresetDetails = MakeButton("View Preset Details", (_, _) => ShowCommandLinePresetDetails());
        _btnSwitchCatalogDetails = MakeButton("View Switch Catalog", (_, _) => ShowSwitchCatalogDetails());
        presetActions.Controls.Add(_cmbCommandLinePreset);
        presetActions.Controls.Add(_btnResetCommandLinePreset);
        presetActions.Controls.Add(_btnCommandLinePresetDetails);
        presetActions.Controls.Add(_btnSwitchCatalogDetails);
        root.Controls.Add(presetActions, 1, 7);
        return root;
    }

    private Control BuildHistoryTabContent()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 2,
            ColumnCount = 1
        };
        _dgvHistory = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            ReadOnly = true,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false
        };
        _dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Timestamp (UTC)", Width = 180 });
        _dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Result", Width = 90 });
        _dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Policies", Width = 90 });
        _dgvHistory.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Backup", Width = 520 });
        root.Controls.Add(_dgvHistory, 0, 0);
        _lblHistoryPointer = new Label { AutoSize = true, Text = "History pointer: 0/0" };
        root.Controls.Add(_lblHistoryPointer, 0, 1);
        return root;
    }

    private Control BuildStatusPanel()
    {
        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Height = 30,
            ColumnCount = 2,
            RowCount = 1
        };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 220));

        _lblStatus = new Label { Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Text = "Ready" };
        _progressStatus = new ProgressBar
        {
            Dock = DockStyle.Fill,
            Style = ProgressBarStyle.Blocks,
            Visible = false,
            MarqueeAnimationSpeed = 30
        };

        root.Controls.Add(_lblStatus, 0, 0);
        root.Controls.Add(_progressStatus, 1, 0);
        return root;
    }

    private void WireEvents()
    {
        _txtSearch.TextChanged += (_, _) => ReloadPolicyGrid();
        _cmbCategory.SelectedIndexChanged += (_, _) => ReloadPolicyGrid();
        _chkWindowsOnly.CheckedChanged += (_, _) => ReloadPolicyGrid();
        _chkConfiguredOnly.CheckedChanged += (_, _) => ReloadPolicyGrid();
        _chkChangedOnly.CheckedChanged += (_, _) => ReloadPolicyGrid();
        _dgvPolicies.SelectionChanged += (_, _) => OnPolicySelectionChanged();
        _cmbHiveTarget.SelectedIndexChanged += async (_, _) => await OnTargetHiveChangedAsync();
        _cmbPolicyPreset.SelectedIndexChanged += (_, _) => OnPolicyPresetSelectionChanged();
        _cmbCommandLinePreset.SelectedIndexChanged += (_, _) => OnCommandLinePresetSelectionChanged();
    }
}




