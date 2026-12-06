using Plan2BIM.Addin.Settings;
using Plan2BIM.Revit.Links;
using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin;

/// <summary>
/// First step of the import when the project has linked drawings: import one of them, placed where
/// the link sits, or a file from disk at the project origin. No Revit dependency.
/// </summary>
internal sealed class ImportSourceForm : Form
{
    private readonly IReadOnlyList<LinkedDrawing> _links;
    private readonly RadioButton _fromLink = new() { Text = "A drawing linked in this project", AutoSize = true, Checked = true };
    private readonly RadioButton _fromFile = new() { Text = "A DXF or DWG file on disk (placed at the project origin)", AutoSize = true };
    private readonly ListView _list = new()
    {
        View = View.Details,
        FullRowSelect = true,
        MultiSelect = false,
        HideSelection = false,
        HeaderStyle = ColumnHeaderStyle.Nonclickable,
        Dock = DockStyle.Fill
    };
    private readonly Label _details = new() { AutoSize = false, Dock = DockStyle.Bottom };

    /// <summary>Builds the dialog.</summary>
    /// <param name="links">The project's linked drawings (at least one).</param>
    /// <param name="preselectedInstanceId">Link selected in Revit before the command; <c>null</c> for none.</param>
    public ImportSourceForm(IReadOnlyList<LinkedDrawing> links, long? preselectedInstanceId = null)
    {
        _links = links ?? throw new ArgumentNullException(nameof(links));

        Text = $"{ProductInfo.Name} - Import source";
        Font = SettingsTheme.Body;
        ForeColor = SettingsTheme.Text;
        BackColor = SettingsTheme.Surface;
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = false;
        ShowInTaskbar = false;
        MinimumSize = LogicalToDeviceUnits(new Size(560, 380));
        Size = LogicalToDeviceUnits(new Size(680, 440));

        var title = new Label
        {
            Text = "Choose the drawing",
            Font = SettingsTheme.PageTitle,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = Scaled(18, 14, 18, 2)
        };
        var subtitle = new Label
        {
            Text = "A linked drawing is placed where the link sits in the model, on the link's level.",
            ForeColor = SettingsTheme.MutedText,
            AutoSize = true,
            Dock = DockStyle.Top,
            Padding = Scaled(18, 0, 18, 10)
        };

        _list.Columns.Add("File", LogicalToDeviceUnits(260));
        _list.Columns.Add("Level", LogicalToDeviceUnits(120));
        _list.Columns.Add("Position", LogicalToDeviceUnits(200));
        foreach (LinkedDrawing link in links)
        {
            var item = new ListViewItem(new[] { link.Name, link.LevelName ?? "-", link.Problem is null ? link.PlacementText : "cannot import" })
            {
                Tag = link,
                ForeColor = link.CanImport ? SettingsTheme.Text : SettingsTheme.Danger
            };
            _list.Items.Add(item);
        }

        int first = Math.Max(0, links.ToList().FindIndex(l => preselectedInstanceId is long id ? l.InstanceId == id : l.CanImport));
        if (_list.Items.Count > 0)
            _list.Items[first].Selected = true;

        _details.Height = LogicalToDeviceUnits(64);
        _details.Padding = Scaled(0, 6, 0, 0);
        _list.SelectedIndexChanged += (_, _) => ShowDetails();
        _list.DoubleClick += (_, _) => Accept();
        _fromLink.CheckedChanged += (_, _) => { _list.Enabled = _fromLink.Checked; ShowDetails(); };

        var body = new Panel { Dock = DockStyle.Fill, Padding = Scaled(18, 0, 18, 0) };
        var listFrame = new Panel { Dock = DockStyle.Fill, Padding = Scaled(18, 4, 0, 0) };
        listFrame.Controls.Add(_list);
        listFrame.Controls.Add(_details);
        _fromLink.Dock = DockStyle.Top;
        _fromFile.Dock = DockStyle.Bottom;
        _fromFile.Padding = Scaled(0, 8, 0, 4);
        body.Controls.Add(listFrame);
        body.Controls.Add(_fromLink);
        body.Controls.Add(_fromFile);

        var next = new Button { Text = "Next" };
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel };
        SettingsTheme.StylePrimary(next);
        SettingsTheme.StyleSecondary(cancel);
        next.Click += (_, _) => Accept();
        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            Dock = DockStyle.Bottom,
            AutoSize = true,
            Padding = Scaled(18, 12, 18, 14),
            BackColor = SettingsTheme.Sidebar
        };
        next.Margin = Padding.Empty;
        cancel.Margin = Scaled(0, 0, 8, 0);
        buttons.Controls.Add(next);
        buttons.Controls.Add(cancel);

        Controls.Add(body);
        Controls.Add(buttons);
        Controls.Add(subtitle);
        Controls.Add(title);
        AcceptButton = next;
        CancelButton = cancel;
        ShowDetails();
    }

    /// <summary>The link to import; <c>null</c> when a file from disk was chosen.</summary>
    public LinkedDrawing? SelectedLink { get; private set; }

    /// <summary>Shows the path, the problem and the notes of the selected link.</summary>
    private void ShowDetails()
    {
        if (!_fromLink.Checked || Selected() is not LinkedDrawing link)
        {
            _details.Text = string.Empty;
            return;
        }

        var lines = new List<string> { link.Path ?? "(no file)" };
        if (link.Problem is not null)
            lines.Add(link.Problem);
        lines.AddRange(link.Notes);
        _details.Text = string.Join(Environment.NewLine, lines);
        _details.ForeColor = link.CanImport ? SettingsTheme.MutedText : SettingsTheme.Danger;
    }

    /// <summary>Closes with the choice, or explains why the selected link cannot be imported.</summary>
    private void Accept()
    {
        if (_fromFile.Checked)
        {
            SelectedLink = null;
            DialogResult = DialogResult.OK;
            return;
        }

        if (Selected() is not LinkedDrawing link)
        {
            MessageBox.Show(this, "Select a linked drawing, or choose a file on disk.", ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (!link.CanImport)
        {
            MessageBox.Show(this, $"{link.Name} cannot be imported.\n\n{link.Problem}", ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        SelectedLink = link;
        DialogResult = DialogResult.OK;
    }

    private LinkedDrawing? Selected() => _list.SelectedItems.Count == 1 ? _list.SelectedItems[0].Tag as LinkedDrawing : null;

    private Padding Scaled(int left, int top, int right, int bottom) =>
        new(LogicalToDeviceUnits(left), LogicalToDeviceUnits(top), LogicalToDeviceUnits(right), LogicalToDeviceUnits(bottom));
}
