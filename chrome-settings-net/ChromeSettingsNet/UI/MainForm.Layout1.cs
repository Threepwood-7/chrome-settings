using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private void InitializeUi()
    {
        Text = "Chrome Settings Net";
        MinimumSize = new Size(1300, 850);
        StartPosition = FormStartPosition.CenterScreen;
        _toolTip = new ToolTip();

        var root = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            RowCount = 3,
            ColumnCount = 1,
            Padding = new Padding(8)
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Controls.Add(root);

        root.Controls.Add(BuildToolbarPanel(), 0, 0);
        root.Controls.Add(BuildMainTabs(), 0, 1);
        root.Controls.Add(BuildStatusPanel(), 0, 2);
    }

    private Control BuildToolbarPanel()
    {
        var panel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            AutoSize = true,
            WrapContents = true,
            FlowDirection = FlowDirection.LeftToRight
        };

        _lblChromeInfo = new Label { AutoSize = true, Width = 440, Text = "Chrome: loading..." };
        panel.Controls.Add(_lblChromeInfo);

        _btnReload = MakeButton("Reload App State", async (_, _) => await ReloadSystemStateAsync());
        _toolTip.SetToolTip(_btnReload, "Reload current Chrome policy state and current command-line environment values from this machine.");
        panel.Controls.Add(_btnReload);

        _btnRefreshPolicyCatalog = MakeButton("Refresh Policy Catalog", async (_, _) => await RefreshCatalogAsync());
        _toolTip.SetToolTip(_btnRefreshPolicyCatalog, "Download the latest Chrome Enterprise policy template JSON and reload the policy list in the app.");
        panel.Controls.Add(_btnRefreshPolicyCatalog);

        _btnRefreshSwitchCatalog = MakeButton("Refresh Switch Catalog", async (_, _) => await RefreshSwitchesAsync());
        _toolTip.SetToolTip(_btnRefreshSwitchCatalog, "Download official Chromium switch sources, rebuild the bundled switch catalog, and revalidate the draft command line.");
        panel.Controls.Add(_btnRefreshSwitchCatalog);

        _btnRefreshChrome = MakeButton("Refresh Chrome Info", async (_, _) => await RefreshChromeVersionAsync());
        _toolTip.SetToolTip(_btnRefreshChrome, "Redetect the locally installed Chrome version and fetch the latest stable version information.");
        panel.Controls.Add(_btnRefreshChrome);

        return panel;
    }

    private Control BuildMainTabs()
    {
        var tabs = new TabControl { Dock = DockStyle.Fill };

        var policiesTab = new TabPage("Policies") { Padding = new Padding(6) };
        policiesTab.Controls.Add(BuildPoliciesTabContent());
        var cmdTab = new TabPage("Command Line") { Padding = new Padding(6) };
        cmdTab.Controls.Add(BuildCommandLineTabContent());
        var historyTab = new TabPage("History") { Padding = new Padding(6) };
        historyTab.Controls.Add(BuildHistoryTabContent());

        tabs.TabPages.Add(policiesTab);
        tabs.TabPages.Add(cmdTab);
        tabs.TabPages.Add(historyTab);
        return tabs;
    }
}
