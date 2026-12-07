using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The problem list under the pages of the import settings, like the error list of an IDE: a bar
/// with the number of errors and warnings, and one row per problem (kind, description, page) that
/// scrolls on its own. Clicking a row opens its page; the full text shows as a tooltip.
/// </summary>
internal sealed class ProblemList : TableLayoutPanel
{
    /// <summary>Rows shown before the list scrolls.</summary>
    private const int VisibleRows = 4;

    private readonly Label _counts;
    private readonly ListView _list;
    private readonly ColumnHeader _kind = new() { Text = "Kind" };
    private readonly ColumnHeader _description = new() { Text = "Description" };
    private readonly ColumnHeader _page = new() { Text = "Page" };
    private string _key = string.Empty;

    /// <summary>Creates an empty list.</summary>
    public ProblemList()
    {
        ColumnCount = 1;
        RowCount = 2;
        Dock = DockStyle.Fill;
        Margin = Padding.Empty;
        Padding = Padding.Empty;
        BackColor = SettingsTheme.Surface;
        RowStyles.Add(new RowStyle(SizeType.AutoSize));
        RowStyles.Add(new RowStyle(SizeType.Percent, 100));

        _counts = new Label
        {
            AutoSize = false,
            Dock = DockStyle.Fill,
            Height = LogicalToDeviceUnits(26),
            TextAlign = ContentAlignment.MiddleLeft,
            BackColor = SettingsTheme.Sidebar,
            Font = SettingsTheme.BodyStrong,
            Padding = new Padding(LogicalToDeviceUnits(20), 0, 0, 0),
            Margin = Padding.Empty
        };

        var icons = new ImageList { ImageSize = new Size(LogicalToDeviceUnits(16), LogicalToDeviceUnits(16)), ColorDepth = ColorDepth.Depth32Bit };
        icons.Images.Add(nameof(ChecklistState.Blocking), SystemIcons.Error.ToBitmap());
        icons.Images.Add(nameof(ChecklistState.Warning), SystemIcons.Warning.ToBitmap());

        _list = new ListView
        {
            View = View.Details,
            FullRowSelect = true,
            MultiSelect = false,
            HeaderStyle = ColumnHeaderStyle.Nonclickable,
            BorderStyle = BorderStyle.None,
            ShowItemToolTips = true,
            SmallImageList = icons,
            Dock = DockStyle.Fill,
            Margin = new Padding(LogicalToDeviceUnits(14), 0, LogicalToDeviceUnits(14), 0)
        };
        _list.Columns.AddRange(new[] { _kind, _description, _page });
        _kind.Width = LogicalToDeviceUnits(90);
        _page.Width = LogicalToDeviceUnits(130);
        _list.Resize += (_, _) => FitColumns();
        _list.MouseClick += (_, e) =>
        {
            if (_list.GetItemAt(e.X, e.Y)?.Tag is ImportSettingsPage page)
                PageRequested?.Invoke(this, page);
        };
        _list.MouseMove += (_, e) => _list.Cursor = _list.GetItemAt(e.X, e.Y) is null ? Cursors.Default : Cursors.Hand;

        Controls.Add(_counts, 0, 0);
        Controls.Add(_list, 0, 1);
        SetItems(Array.Empty<(ChecklistState, string, ImportSettingsPage)>());
    }

    /// <summary>Raised when a row is clicked: the page that fixes it.</summary>
    public event EventHandler<ImportSettingsPage>? PageRequested;

    /// <summary>Height that shows the bar, the column headers and <see cref="VisibleRows"/> rows.</summary>
    public int PreferredListHeight
    {
        get
        {
            int row = Math.Max(_list.Font.Height + LogicalToDeviceUnits(5), LogicalToDeviceUnits(20));
            return _counts.Height + row * (VisibleRows + 1) + LogicalToDeviceUnits(6);
        }
    }

    /// <summary>Shows the problems, worst first; nothing is redrawn when they did not change.</summary>
    /// <param name="items">State, text and page of each problem.</param>
    public void SetItems(IReadOnlyList<(ChecklistState State, string Text, ImportSettingsPage Page)> items)
    {
        string key = string.Join("\n", items.Select(i => $"{i.State}|{i.Page.Title}|{i.Text}"));
        if (key == _key && _list.Items.Count == items.Count)
            return;
        _key = key;

        int errors = items.Count(i => i.State == ChecklistState.Blocking);
        int warnings = items.Count(i => i.State == ChecklistState.Warning);
        _counts.Text = errors + warnings == 0
            ? "No errors or warnings"
            : $"{errors} error{(errors == 1 ? string.Empty : "s")}    {warnings} warning{(warnings == 1 ? string.Empty : "s")}";
        _counts.ForeColor = errors > 0 ? SettingsTheme.Danger : warnings > 0 ? SettingsTheme.Warning : SettingsTheme.MutedText;

        _list.BeginUpdate();
        _list.Items.Clear();
        foreach ((ChecklistState state, string text, ImportSettingsPage page) in items)
        {
            bool error = state == ChecklistState.Blocking;
            var item = new ListViewItem(error ? "Error" : "Warning", state.ToString())
            {
                Tag = page,
                ToolTipText = text,
                ForeColor = error ? SettingsTheme.Danger : SettingsTheme.Warning
            };
            item.SubItems.Add(text);
            item.SubItems.Add(new ListViewItem.ListViewSubItem(item, page.Title) { ForeColor = SettingsTheme.Accent });
            item.UseItemStyleForSubItems = false;
            item.SubItems[1].ForeColor = SettingsTheme.Text;
            _list.Items.Add(item);
        }

        _list.EndUpdate();
        FitColumns();
    }

    /// <summary>The description takes the width the kind and the page leave.</summary>
    private void FitColumns()
    {
        int width = _list.ClientSize.Width - _kind.Width - _page.Width;
        if (width > 50)
            _description.Width = width;
    }
}
