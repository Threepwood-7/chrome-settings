using ChromeSettingsNet.Models;
using ChromeSettingsNet.Services;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm : Form
{
    private readonly AppServices _services;

    private List<PolicyCatalogItem> _catalog = [];
    private Dictionary<string, PolicyDraftItem> _drafts = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<BuiltinPresetDefinition> _builtinPresets = [];
    private Dictionary<string, BuiltinPresetDefinition> _builtinPresetsById = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _managedPolicyPresetKeys = new(StringComparer.OrdinalIgnoreCase);
    private IReadOnlyList<BuiltinCommandLinePresetDefinition> _builtinCommandLinePresets = [];
    private Dictionary<string, BuiltinCommandLinePresetDefinition> _builtinCommandLinePresetsById = new(StringComparer.OrdinalIgnoreCase);
    private HashSet<string> _managedCommandLinePresetArgs = new(StringComparer.OrdinalIgnoreCase);
    private string? _selectedPolicyName;
    private string _currentUserCmdValue = string.Empty;
    private bool _suspendPrivacyLevelSelectionEvents;
    private bool _isBusy;

    private Label _lblChromeInfo = null!;
    private Label _lblStatus = null!;
    private Label _lblHistoryPointer = null!;
    private ProgressBar _progressStatus = null!;
    private ToolTip _toolTip = null!;
    private ComboBox _cmbHiveTarget = null!;
    private Button _btnReload = null!;
    private Button _btnRefreshPolicyCatalog = null!;
    private Button _btnRefreshSwitchCatalog = null!;
    private Button _btnRefreshChrome = null!;
    private ComboBox _cmbPolicyPreset = null!;
    private Button _btnResetPolicyPreset = null!;
    private Button _btnPolicyPresetDetails = null!;
    private Form? _presetDetailsForm;
    private TextBox? _presetDetailsTextBox;
    private ComboBox _cmbCommandLinePreset = null!;
    private Button _btnResetCommandLinePreset = null!;
    private Button _btnCommandLinePresetDetails = null!;
    private Button _btnSwitchCatalogDetails = null!;
    private Form? _commandLinePresetDetailsForm;
    private TextBox? _commandLinePresetDetailsTextBox;
    private Form? _switchCatalogDetailsForm;
    private TextBox? _switchCatalogDetailsTextBox;

    private TextBox _txtSearch = null!;
    private ComboBox _cmbCategory = null!;
    private CheckBox _chkWindowsOnly = null!;
    private CheckBox _chkConfiguredOnly = null!;
    private CheckBox _chkChangedOnly = null!;
    private DataGridView _dgvPolicies = null!;

    private Label _lblPolicyName = null!;
    private Label _lblPolicyType = null!;
    private TextBox _txtPolicyDescription = null!;
    private CheckBox _chkPolicyConfigured = null!;
    private Label _lblEditorError = null!;
    private CheckBox _chkBoolValue = null!;
    private NumericUpDown _numIntValue = null!;
    private ComboBox _cmbEnumValue = null!;
    private TextBox _txtStringValue = null!;
    private TextBox _txtListValue = null!;
    private TextBox _txtJsonValue = null!;

    private TextBox _txtEnvProcess = null!;
    private TextBox _txtEnvUser = null!;
    private TextBox _txtEnvMachine = null!;
    private TextBox _txtCmdDraft = null!;
    private CheckBox _chkCmdDeduplicate = null!;
    private TextBox _txtCmdNormalized = null!;
    private ListBox _lstCmdWarnings = null!;

    private DataGridView _dgvHistory = null!;

    public MainForm(AppServices services)
    {
        _services = services;
        InitializeUi();
        WireEvents();
        Shown += async (_, _) => await InitializeAsync();
    }

    private void SetStatus(string message)
    {
        _lblStatus.Text = message;
    }

    private void SetBusyStatus(string message)
    {
        SetStatus(message);
        _progressStatus.Visible = true;
        _progressStatus.Style = ProgressBarStyle.Marquee;
    }

    private void ClearBusyStatus(string message)
    {
        _progressStatus.Visible = false;
        _progressStatus.Style = ProgressBarStyle.Blocks;
        SetStatus(message);
    }

    private void ShowError(string message)
    {
        _progressStatus.Visible = false;
        _progressStatus.Style = ProgressBarStyle.Blocks;
        SetStatus(message);
        MessageBox.Show(this, message, "Chrome Settings Net", MessageBoxButtons.OK, MessageBoxIcon.Error);
    }

    private PolicyHiveTarget GetSelectedHiveTarget()
    {
        return _cmbHiveTarget.SelectedItem is PolicyHiveTarget selected ? selected : PolicyHiveTarget.CurrentUser;
    }

    private static readonly string[] SharedPrivacyLevelPresetIds =
    [
        "privacy-balanced",
        "privacy-strict",
        "privacy-paranoid",
        "privacy-extreme"
    ];

    private static bool IsSharedPrivacyLevelPresetId(string? presetId)
    {
        return !string.IsNullOrWhiteSpace(presetId) &&
               SharedPrivacyLevelPresetIds.Any(id => string.Equals(id, presetId, StringComparison.OrdinalIgnoreCase));
    }

    private static int GetSharedPrivacyLevelOrder(string? presetId)
    {
        if (string.IsNullOrWhiteSpace(presetId))
        {
            return int.MaxValue;
        }

        for (var i = 0; i < SharedPrivacyLevelPresetIds.Length; i += 1)
        {
            if (string.Equals(SharedPrivacyLevelPresetIds[i], presetId, StringComparison.OrdinalIgnoreCase))
            {
                return i;
            }
        }

        return int.MaxValue;
    }

    private IReadOnlyList<BuiltinPresetDefinition> GetSharedPolicyPresets()
    {
        return SharedPrivacyLevelPresetIds
            .Select(id => _builtinPresetsById.TryGetValue(id, out var preset) ? preset : null)
            .Where(preset => preset is not null)
            .Cast<BuiltinPresetDefinition>()
            .ToList();
    }

    private IReadOnlyList<BuiltinCommandLinePresetDefinition> GetSharedCommandLinePresets()
    {
        return SharedPrivacyLevelPresetIds
            .Select(id => _builtinCommandLinePresetsById.TryGetValue(id, out var preset) ? preset : null)
            .Where(preset => preset is not null)
            .Cast<BuiltinCommandLinePresetDefinition>()
            .ToList();
    }

    private static string BuildMissingSharedPrivacyLevelsMessage(IEnumerable<string> availableIds)
    {
        var available = availableIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing = SharedPrivacyLevelPresetIds.Where(id => !available.Contains(id)).ToList();
        return missing.Count == 0
            ? string.Empty
            : $"Missing shared privacy levels: {string.Join(", ", missing)}";
    }

    private void SuspendPrivacyLevelSelectionEvents(Action action)
    {
        _suspendPrivacyLevelSelectionEvents = true;
        try
        {
            action();
        }
        finally
        {
            _suspendPrivacyLevelSelectionEvents = false;
        }
    }

    private static void SelectPrivacyLevelComboItem(ComboBox comboBox, string? presetId)
    {
        var selectedIndex = -1;

        for (var i = 0; i < comboBox.Items.Count; i += 1)
        {
            if (comboBox.Items[i] is PrivacyLevelComboItem item &&
                string.Equals(item.Id, presetId, StringComparison.OrdinalIgnoreCase))
            {
                selectedIndex = i;
                break;
            }
        }

        comboBox.SelectedIndex = selectedIndex;
    }

    private static Button MakeButton(string text, EventHandler onClick)
    {
        var button = new Button
        {
            AutoSize = true,
            Text = text,
            Margin = new Padding(3)
        };
        button.Click += onClick;
        return button;
    }

    private async Task RunBusyOperationAsync(string initialMessage, Func<Task> operation, string successMessage)
    {
        if (_isBusy)
        {
            SetStatus("Another refresh is already running.");
            return;
        }

        _isBusy = true;
        SetBusyState(true);
        SetBusyStatus(initialMessage);

        try
        {
            await operation();
            ClearBusyStatus(successMessage);
        }
        catch
        {
            _progressStatus.Visible = false;
            _progressStatus.Style = ProgressBarStyle.Blocks;
            throw;
        }
        finally
        {
            SetBusyState(false);
            _isBusy = false;
        }
    }

    private void SetBusyState(bool busy)
    {
        UseWaitCursor = busy;

        _btnReload.Enabled = !busy;
        _btnRefreshPolicyCatalog.Enabled = !busy;
        _btnRefreshSwitchCatalog.Enabled = !busy;
        _btnRefreshChrome.Enabled = !busy;
        _cmbHiveTarget.Enabled = !busy;
        _cmbPolicyPreset.Enabled = !busy && _cmbPolicyPreset.Items.Count > 0;
        _cmbCommandLinePreset.Enabled = !busy && _cmbCommandLinePreset.Items.Count > 0;
        _btnResetPolicyPreset.Enabled = !busy;
        _btnResetCommandLinePreset.Enabled = !busy;
    }

    private sealed class EnumComboItem
    {
        public EnumComboItem(string label, string jsonValue)
        {
            Label = label;
            JsonValue = jsonValue;
        }

        public string Label { get; }

        public string JsonValue { get; }

        public override string ToString() => Label;
    }

    private sealed class PrivacyLevelComboItem
    {
        public PrivacyLevelComboItem(string id, string name)
        {
            Id = id;
            Name = name;
        }

        public string Id { get; }

        public string Name { get; }

        public override string ToString() => Name;
    }
}


