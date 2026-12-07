using Plan2BIM.Addin.Settings;
using System.Drawing;
using System.Text;
using System.Windows.Forms;

namespace Plan2BIM.Addin;

/// <summary>Style of a line of the import summary.</summary>
internal enum SummaryLineStyle
{
    /// <summary>Plain text: counts, information sections.</summary>
    Normal,

    /// <summary>Title of an information section.</summary>
    Title,

    /// <summary>Line of a warning or error section, in red.</summary>
    Problem,

    /// <summary>Title of a warning or error section, in red and bold.</summary>
    ProblemTitle
}

/// <summary>The lines of the import summary with their styles; also gives them as plain text for the clipboard.</summary>
internal sealed class SummaryText
{
    private readonly List<(string Text, SummaryLineStyle Style)> _lines = new();

    /// <summary>The lines in order.</summary>
    public IReadOnlyList<(string Text, SummaryLineStyle Style)> Lines => _lines;

    /// <summary>Adds a line.</summary>
    /// <param name="text">Text of the line.</param>
    /// <param name="style">How the line is shown.</param>
    public void Add(string text = "", SummaryLineStyle style = SummaryLineStyle.Normal) => _lines.Add((text, style));

    /// <summary>Adds an empty line and a section title, red when the section reports problems.</summary>
    /// <param name="title">Title with its count.</param>
    /// <param name="problem">Whether the section is a warning or an error.</param>
    public void Section(string title, bool problem)
    {
        Add();
        Add(title, problem ? SummaryLineStyle.ProblemTitle : SummaryLineStyle.Title);
    }

    /// <summary>Adds a list item of a section, red when the section reports problems.</summary>
    /// <param name="text">Text of the item, without the dash.</param>
    /// <param name="problem">Whether the section is a warning or an error.</param>
    public void Item(string text, bool problem) =>
        Add($"  - {text}", problem ? SummaryLineStyle.Problem : SummaryLineStyle.Normal);

    /// <inheritdoc />
    public override string ToString()
    {
        var sb = new StringBuilder();
        foreach (var (text, _) in _lines)
            sb.AppendLine(text);
        return sb.ToString();
    }
}

/// <summary>
/// The summary shown after an import: a heading and the report, with warning and error sections
/// in red. The report scrolls and can be copied; the dialog has no Revit dependency.
/// </summary>
internal sealed class ImportSummaryForm : Form
{
    /// <summary>Builds the dialog.</summary>
    /// <param name="heading">Line above the report, for example "Import finished with issues".</param>
    /// <param name="summary">The report.</param>
    /// <param name="offerBack">
    /// Whether the import can still be undone: Keep (OK) keeps it, Back (Retry) undoes it and opens
    /// the settings again. Closing the dialog keeps it.
    /// </param>
    public ImportSummaryForm(string heading, SummaryText summary, bool offerBack = false)
    {
        Text = ProductInfo.Name;
        Font = SettingsTheme.Body;
        ForeColor = SettingsTheme.Text;
        BackColor = SettingsTheme.Surface;
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        ShowInTaskbar = false;
        MinimumSize = LogicalToDeviceUnits(new Size(480, 320));
        Size = LogicalToDeviceUnits(new Size(760, 560));

        var title = new Label
        {
            Text = heading,
            Font = SettingsTheme.PageTitle,
            ForeColor = SettingsTheme.Accent,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = Scaled(18, 14, 18, 10)
        };

        var report = new RichTextBox
        {
            ReadOnly = true,
            BorderStyle = BorderStyle.None,
            BackColor = SettingsTheme.Surface,
            Font = SettingsTheme.Body,
            Dock = DockStyle.Fill,
            DetectUrls = false,
            WordWrap = true,
            ScrollBars = RichTextBoxScrollBars.Vertical
        };
        Fill(report, summary);
        report.ContextMenuStrip = CopyMenu(report);

        var frame = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = Scaled(18, 0, 18, 0),
            BackColor = SettingsTheme.Surface
        };
        var border = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = Scaled(1, 1, 1, 1),
            BackColor = SettingsTheme.Border
        };
        var inner = new Panel
        {
            Dock = DockStyle.Fill,
            Padding = Scaled(10, 8, 4, 8),
            BackColor = SettingsTheme.Surface
        };
        inner.Controls.Add(report);
        border.Controls.Add(inner);
        frame.Controls.Add(border);

        var ok = new Button { Text = offerBack ? "Keep" : "OK", DialogResult = DialogResult.OK };
        var back = new Button { Text = "‹ Back", DialogResult = DialogResult.Retry };
        SettingsTheme.StyleSecondary(back);
        var copy = new Button { Text = "Copy" };
        SettingsTheme.StylePrimary(ok);
        SettingsTheme.StyleSecondary(copy);
        copy.Click += (_, _) =>
        {
            Clipboard.SetText(summary.ToString());
            copy.Text = "Copied";
        };

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Bottom,
            AutoSize = true,
            Padding = Scaled(18, 12, 18, 14),
            BackColor = SettingsTheme.Surface
        };
        ok.Margin = Padding.Empty;
        copy.Margin = Scaled(0, 0, 8, 0);
        buttons.Controls.Add(ok);
        back.Margin = Scaled(0, 0, 8, 0);
        if (offerBack)
            buttons.Controls.Add(back);
        buttons.Controls.Add(copy);

        Controls.Add(frame);
        Controls.Add(buttons);
        if (offerBack)
            Controls.Add(new Label
            {
                Text = "The elements have been created. Click Keep to finish, or Back to undo the import and return to the settings.",
                ForeColor = SettingsTheme.MutedText,
                AutoSize = true,
                Dock = DockStyle.Top,
                Padding = Scaled(18, 0, 18, 10)
            });
        Controls.Add(title);
        AcceptButton = ok;
        CancelButton = ok;
        ActiveControl = ok;
    }

    /// <summary>
    /// The right-click menu of the report: Copy (the selected text; offered only with a selection)
    /// and Select all. Ctrl+C and Ctrl+A work as well.
    /// </summary>
    private static ContextMenuStrip CopyMenu(RichTextBox report)
    {
        var menu = new ContextMenuStrip();
        var copy = new ToolStripMenuItem("Copy", null, (_, _) => report.Copy()) { ShortcutKeyDisplayString = "Ctrl+C" };
        var selectAll = new ToolStripMenuItem("Select all", null, (_, _) => report.SelectAll()) { ShortcutKeyDisplayString = "Ctrl+A" };
        menu.Items.Add(copy);
        menu.Items.Add(selectAll);
        menu.Opening += (_, _) => copy.Enabled = report.SelectionLength > 0;
        return menu;
    }

    /// <summary>Writes the lines into the box with their colours and weights.</summary>
    private static void Fill(RichTextBox box, SummaryText summary)
    {
        for (int i = 0; i < summary.Lines.Count; i++)
        {
            var (text, style) = summary.Lines[i];
            box.SelectionStart = box.TextLength;
            box.SelectionLength = 0;
            box.SelectionColor = style is SummaryLineStyle.Problem or SummaryLineStyle.ProblemTitle
                ? SettingsTheme.Danger
                : SettingsTheme.Text;
            box.SelectionFont = style is SummaryLineStyle.Title or SummaryLineStyle.ProblemTitle
                ? SettingsTheme.BodyStrong
                : SettingsTheme.Body;
            box.AppendText(i < summary.Lines.Count - 1 ? text + "\n" : text);
        }

        box.SelectionStart = 0;
        box.SelectionLength = 0;
    }

    private Padding Scaled(int left, int top, int right, int bottom) => new(
        LogicalToDeviceUnits(left), LogicalToDeviceUnits(top), LogicalToDeviceUnits(right), LogicalToDeviceUnits(bottom));
}
