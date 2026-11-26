using System.Drawing;
using System.Windows.Forms;

namespace DxfToRevit.Addin.Settings;

/// <summary>
/// The frame of a settings dialog with pages: a sidebar with the dialog title and the page
/// navigation, the page shown on the right and a button bar. It has no Revit dependency; the
/// subclass (<see cref="ImportSettingsForm"/>) adds the pages and their controls.
/// </summary>
/// <remarks>
/// The dialog is landscape, with the aspect ratio of the screen it opens on, and resizable. A page
/// has a narrow column on the left (what it imports, <see cref="SetPageSide"/>) and its option
/// groups on the right, which flow from left to right and wrap; the page scrolls when they do not
/// fit, so nothing is cut off on a small screen. Ctrl+Tab and Ctrl+Shift+Tab switch pages.
/// </remarks>
internal class PagedSettingsForm : Form
{
    /// <summary>Share of the screen working area the dialog takes in each direction.</summary>
    private const double ScreenShare = 0.8;

    private readonly FlowLayoutPanel _navigation;
    private readonly Panel _content;
    private readonly List<PageView> _pages = new();
    private PageView? _current;

    /// <summary>Builds the frame.</summary>
    /// <param name="title">Dialog title, at the top of the sidebar.</param>
    /// <param name="subtitle">Line under the title, for example the DXF file name.</param>
    /// <param name="acceptText">Text of the button that confirms the dialog.</param>
    protected PagedSettingsForm(string title, string subtitle, string acceptText)
    {
        Font = SettingsTheme.Body;
        ForeColor = SettingsTheme.Text;
        BackColor = SettingsTheme.Surface;
        FormBorderStyle = FormBorderStyle.Sizable;
        StartPosition = FormStartPosition.CenterScreen;
        MinimizeBox = false;
        MaximizeBox = true;
        ShowInTaskbar = false;
        SizeToScreen();

        int sidebarWidth = LogicalToDeviceUnits(250);
        var brand = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 2,
            AutoSize = true,
            Dock = DockStyle.Fill,
            Padding = Scaled(20, 20, 16, 16),
            Margin = Padding.Empty
        };
        brand.Controls.Add(new Label
        {
            Text = title,
            Font = SettingsTheme.HeaderTitle,
            AutoSize = true,
            Margin = Padding.Empty
        }, 0, 0);
        brand.Controls.Add(new Label
        {
            Text = subtitle,
            ForeColor = SettingsTheme.MutedText,
            Font = SettingsTheme.Small,
            AutoSize = true,
            MaximumSize = new Size(sidebarWidth - LogicalToDeviceUnits(40), 0),
            Margin = Scaled(1, 4, 0, 0)
        }, 0, 1);

        _navigation = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown,
            WrapContents = false,
            AutoScroll = true,
            Dock = DockStyle.Fill,
            Padding = Scaled(8, 0, 8, 12),
            Margin = Padding.Empty
        };
        _navigation.Resize += (_, _) => FitNavigationItems();

        var sidebar = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 2,
            Dock = DockStyle.Fill,
            BackColor = SettingsTheme.Sidebar,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        sidebar.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        sidebar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        sidebar.Controls.Add(brand, 0, 0);
        sidebar.Controls.Add(_navigation, 0, 1);

        _content = new Panel
        {
            Dock = DockStyle.Fill,
            BackColor = SettingsTheme.Surface,
            Padding = Scaled(28, 20, 12, 4),
            Margin = Padding.Empty
        };

        var body = new TableLayoutPanel
        {
            ColumnCount = 3,
            RowCount = 1,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, sidebarWidth));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 1));
        body.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        body.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        body.Controls.Add(sidebar, 0, 0);
        body.Controls.Add(Line(), 1, 0);
        body.Controls.Add(_content, 2, 0);

        AcceptButtonControl = new Button { Text = acceptText, DialogResult = DialogResult.OK, Margin = Scaled(8, 0, 0, 0) };
        SettingsTheme.StylePrimary(AcceptButtonControl);
        var cancel = new Button { Text = "Cancel", DialogResult = DialogResult.Cancel, Margin = Padding.Empty };
        SettingsTheme.StyleSecondary(cancel);

        var buttons = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            WrapContents = false,
            Anchor = AnchorStyles.Right,
            Margin = Padding.Empty
        };
        buttons.Controls.Add(AcceptButtonControl);
        buttons.Controls.Add(cancel);

        var footer = new TableLayoutPanel
        {
            ColumnCount = 2,
            RowCount = 1,
            AutoSize = true,
            Dock = DockStyle.Fill,
            BackColor = SettingsTheme.Sidebar,
            Padding = Scaled(20, 10, 20, 10),
            Margin = Padding.Empty
        };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.Controls.Add(new Label
        {
            Text = "Ctrl+Tab: next page",
            ForeColor = SettingsTheme.MutedText,
            Font = SettingsTheme.Small,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty
        }, 0, 0);
        footer.Controls.Add(buttons, 1, 0);

        var root = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 3,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(body, 0, 0);
        root.Controls.Add(Line(), 0, 1);
        root.Controls.Add(footer, 0, 2);
        Controls.Add(root);

        AcceptButton = AcceptButtonControl;
        CancelButton = cancel;
    }

    /// <summary>The button that confirms the dialog.</summary>
    protected Button AcceptButtonControl { get; }

    /// <summary>Whether a page was added.</summary>
    /// <param name="page">Page.</param>
    protected bool HasPage(ImportSettingsPage page) => _pages.Any(p => p.Page == page);

    /// <summary>Adds a page (once); the first page added is shown.</summary>
    /// <param name="page">Page to add.</param>
    protected void AddPage(ImportSettingsPage page)
    {
        if (HasPage(page))
            return;

        var view = new PageView(page, this);
        view.Button.Click += (_, _) => ShowPage(page);
        _pages.Add(view);
        _navigation.Controls.Add(view.Button);
        _content.Controls.Add(view.Root);
        FitNavigationItems();
        if (_current is null)
            ShowPage(page);
    }

    /// <summary>Puts a control in the narrow left column of a page (what the page imports).</summary>
    /// <param name="page">Page added with <see cref="AddPage"/>.</param>
    /// <param name="control">Control to add; its docking is removed.</param>
    protected void SetPageSide(ImportSettingsPage page, Control control)
    {
        PageView view = Find(page);
        control.Dock = DockStyle.None;
        control.Margin = Scaled(0, 0, 20, 16);
        view.Side.Controls.Add(control);
    }

    /// <summary>Adds an option group to a page, after its other groups.</summary>
    /// <param name="page">Page added with <see cref="AddPage"/>.</param>
    /// <param name="control">Control to add; its docking is removed, as the page arranges its controls.</param>
    protected void AddToPage(ImportSettingsPage page, Control control)
    {
        PageView view = Find(page);
        control.Dock = DockStyle.None;
        control.Margin = Scaled(0, 0, 16, 16);
        view.Groups.Controls.Add(control);
    }

    /// <summary>Sets the detail line of a page in the navigation.</summary>
    /// <param name="page">Page added with <see cref="AddPage"/>.</param>
    /// <param name="detail">Short text, for example what the page imports.</param>
    protected void SetPageDetail(ImportSettingsPage page, string detail) => Find(page).Button.Detail = detail;

    /// <summary>Shows a page; ignored for a page that was not added.</summary>
    /// <param name="page">Page to show.</param>
    protected void ShowPage(ImportSettingsPage page)
    {
        PageView? view = _pages.FirstOrDefault(p => p.Page == page);
        if (view is null || view == _current)
            return;

        _content.SuspendLayout();
        if (_current is not null)
        {
            _current.Root.Visible = false;
            _current.Button.Selected = false;
        }

        _current = view;
        view.Root.Visible = true;
        view.Button.Selected = true;
        _content.ResumeLayout();
    }

    /// <inheritdoc />
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (_pages.Count > 1 && _current is not null &&
            (keyData == (Keys.Control | Keys.Tab) || keyData == (Keys.Control | Keys.Shift | Keys.Tab)))
        {
            int step = (keyData & Keys.Shift) != 0 ? -1 : 1;
            int index = (_pages.IndexOf(_current) + step + _pages.Count) % _pages.Count;
            ShowPage(_pages[index].Page);
            return true;
        }

        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Landscape size with the aspect ratio of the screen, within its working area.</summary>
    private void SizeToScreen()
    {
        Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
        var minimum = new Size(
            Math.Min(area.Width, LogicalToDeviceUnits(960)),
            Math.Min(area.Height, LogicalToDeviceUnits(600)));
        MinimumSize = minimum;
        Size = new Size(
            Math.Min(area.Width, Math.Max(minimum.Width, (int)(area.Width * ScreenShare))),
            Math.Min(area.Height, Math.Max(minimum.Height, (int)(area.Height * ScreenShare))));
    }

    /// <summary>Makes the navigation items as wide as the navigation.</summary>
    private void FitNavigationItems()
    {
        int width = _navigation.ClientSize.Width - _navigation.Padding.Horizontal;
        if (width <= 0)
            return;
        foreach (PageView view in _pages)
            view.Button.Width = width;
    }

    private PageView Find(ImportSettingsPage page) =>
        _pages.FirstOrDefault(p => p.Page == page)
        ?? throw new ArgumentException($"The page '{page.Title}' was not added.", nameof(page));

    /// <summary>A one-pixel separator line.</summary>
    private static Panel Line() => new() { BackColor = SettingsTheme.Border, Dock = DockStyle.Fill, Margin = Padding.Empty };

    private Padding Scaled(int left, int top, int right, int bottom) => new(
        LogicalToDeviceUnits(left), LogicalToDeviceUnits(top), LogicalToDeviceUnits(right), LogicalToDeviceUnits(bottom));

    /// <summary>
    /// The controls of one page: title and description above, then a scrolling area with the side
    /// column on the left and the flowing option groups on the right.
    /// </summary>
    private sealed class PageView
    {
        public PageView(ImportSettingsPage page, PagedSettingsForm form)
        {
            Page = page;
            Button = new SettingsNavigationButton(page.Title);

            var description = new Label
            {
                Text = page.Description,
                ForeColor = SettingsTheme.MutedText,
                AutoSize = true,
                Margin = form.Scaled(0, 4, 0, 16)
            };

            Side = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                WrapContents = false,
                AutoSize = true,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            Groups = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };

            var columns = new TableLayoutPanel
            {
                ColumnCount = 2,
                RowCount = 1,
                Dock = DockStyle.Top,
                AutoSize = true,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
            columns.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            columns.Controls.Add(Side, 0, 0);
            columns.Controls.Add(Groups, 1, 0);

            // Scrolls when the groups do not fit; the groups wrap at the visible width.
            var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
            scroller.Controls.Add(columns);

            // Never narrower than the side column and the widest group: scroll sideways instead of cutting it off.
            scroller.Layout += (_, _) =>
            {
                int widest = Groups.Controls.Cast<Control>()
                    .Select(c => c.PreferredSize.Width + c.Margin.Horizontal)
                    .DefaultIfEmpty(0)
                    .Max();
                var minimum = new Size(Side.PreferredSize.Width + Side.Margin.Horizontal + widest, 0);
                if (scroller.AutoScrollMinSize != minimum)
                    scroller.AutoScrollMinSize = minimum;
            };

            Root = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 3,
                Dock = DockStyle.Fill,
                Visible = false,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            Root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            Root.Controls.Add(new Label
            {
                Text = page.Title,
                Font = SettingsTheme.PageTitle,
                AutoSize = true,
                Margin = Padding.Empty
            }, 0, 0);
            Root.Controls.Add(description, 0, 1);
            Root.Controls.Add(scroller, 0, 2);

            // Wrap the description at the page width.
            Root.Resize += (_, _) => description.MaximumSize = new Size(Math.Max(100, Root.ClientSize.Width - 8), 0);
        }

        public ImportSettingsPage Page { get; }

        public SettingsNavigationButton Button { get; }

        public TableLayoutPanel Root { get; }

        public FlowLayoutPanel Side { get; }

        public FlowLayoutPanel Groups { get; }
    }
}
