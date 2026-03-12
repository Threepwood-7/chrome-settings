using System.Text;
using ChromeSettingsNet.Models;

namespace ChromeSettingsNet.UI;

public sealed partial class MainForm
{
    private void ShowSwitchCatalogDetails()
    {
        var text = BuildSwitchCatalogDetailsText();

        if (_switchCatalogDetailsForm is not null && !_switchCatalogDetailsForm.IsDisposed)
        {
            _switchCatalogDetailsTextBox!.Text = text;
            _switchCatalogDetailsForm.Show();
            _switchCatalogDetailsForm.BringToFront();
            return;
        }

        _switchCatalogDetailsForm = new Form
        {
            Text = "Official Chromium Switch Catalog",
            Width = 980,
            Height = 700,
            StartPosition = FormStartPosition.CenterParent
        };

        _switchCatalogDetailsTextBox = new TextBox
        {
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Both,
            Font = new Font(FontFamily.GenericMonospace, 9f),
            Text = text
        };

        _switchCatalogDetailsForm.Controls.Add(_switchCatalogDetailsTextBox);
        _switchCatalogDetailsForm.FormClosed += (_, _) =>
        {
            _switchCatalogDetailsForm = null;
            _switchCatalogDetailsTextBox = null;
        };

        _switchCatalogDetailsForm.Show(this);
    }

    private string BuildSwitchCatalogDetailsText()
    {
        var entries = _services.CommandLine.GetCatalogEntries()
            .OrderBy(entry => entry.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var sb = new StringBuilder();
        sb.AppendLine("Official Chromium Switch Catalog");
        sb.AppendLine("===============================");
        sb.AppendLine($"Entries: {entries.Count}");
        sb.AppendLine("Source root: https://chromium.googlesource.com/chromium/src/+/HEAD");
        sb.AppendLine();

        foreach (var entry in entries)
        {
            sb.AppendLine($"Switch: {entry.Name}");
            sb.AppendLine($"Source file: {entry.SourcePath}");
            sb.AppendLine($"Source URL: {entry.SourceUrl}");
            sb.AppendLine($"Test-only: {entry.IsTestOnly}");
            sb.AppendLine($"Description: {(string.IsNullOrWhiteSpace(entry.Description) ? "<none>" : entry.Description)}");
            sb.AppendLine();
        }

        if (entries.Count == 0)
        {
            sb.AppendLine("No switch catalog entries are loaded.");
        }

        return sb.ToString();
    }
}
