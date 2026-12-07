using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The frame of a settings dialog with pages: a sidebar with the dialog title and the page
/// navigation, the page shown on the right and a button bar. It has no Revit dependency; the
/// subclass (<see cref="ImportSettingsForm"/>) adds the pages and their controls.
/// </summary>
/// <remarks>
/// A page has a row at the top (what it imports, <see cref="SetPageTop"/>) and its option groups
/// below it. Every group is as wide as the widest group of all pages, so groups standing one under
/// the other end on the same line, and the dialog opens just wide enough for them and as high as
/// its highest page, within the screen. It is resizable; a page scrolls when its groups do not fit,
/// so nothing is cut off on a small screen. Ctrl+Tab and Ctrl+Shift+Tab switch pages.
/// </remarks>
internal class PagedSettingsForm : Form
{
    /// <summary>Smallest size of the dialog, in logical pixels.</summary>
    private static readonly Size SmallestSize = new(720, 480);

    private readonly FlowLayoutPanel _navigation;
    private readonly Panel _content;
    private readonly int _sidebarWidth;
    private readonly List<PageView> _pages = new();
    private PageView? _current;
    private readonly Label _footerMessage;
    private readonly FlowLayoutPanel _buttons;
    private readonly Panel _header;
    private readonly Panel _headerLine;
    private readonly ProblemList _problems;
    private readonly TableLayoutPanel _root;

    /// <summary>Root row of the line above the problem list; the list is in the next row.</summary>
    private const int ProblemsRow = 3;

    /// <summary>Builds the frame.</summary>
    /// <param name="title">Dialog title, at the top of the sidebar.</param>
    /// <param name="subtitle">Line under the title, for example the drawing file name.</param>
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
        MinimumSize = LogicalToDeviceUnits(SmallestSize);
        Size = MinimumSize;

        _sidebarWidth = LogicalToDeviceUnits(250);
        int sidebarWidth = _sidebarWidth;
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

        var buttons = _buttons = new FlowLayoutPanel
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
        _footerMessage = new Label
        {
            Text = "Ctrl+Tab: next page",
            ForeColor = SettingsTheme.MutedText,
            Font = SettingsTheme.Small,
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = Padding.Empty
        };
        footer.Controls.Add(_footerMessage, 0, 0);
        footer.Controls.Add(buttons, 1, 0);

        _header = new Panel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            BackColor = SettingsTheme.Surface,
            Padding = Scaled(20, 10, 20, 10),
            Margin = Padding.Empty,
            Visible = false
        };
        _headerLine = Line();
        _headerLine.Visible = false;

        _problems = new ProblemList();
        _problems.PageRequested += (_, page) => ShowPage(page);

        var root = new TableLayoutPanel
        {
            ColumnCount = 1,
            RowCount = 7,
            Dock = DockStyle.Fill,
            Margin = Padding.Empty,
            Padding = Padding.Empty
        };
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 0));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 1));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(_header, 0, 0);
        root.Controls.Add(_headerLine, 0, 1);
        root.Controls.Add(body, 0, 2);
        root.Controls.Add(Line(), 0, ProblemsRow);
        root.Controls.Add(_problems, 0, ProblemsRow + 1);
        root.Controls.Add(Line(), 0, 5);
        root.Controls.Add(footer, 0, 6);
        _root = root;
        Controls.Add(root);

        AcceptButton = AcceptButtonControl;
        CancelButton = cancel;
    }

    /// <summary>The page shown; <c>null</c> before the first page is added.</summary>
    protected ImportSettingsPage? CurrentPage => _current?.Page;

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

    /// <summary>Puts a control in the row at the top of a page, above its option groups (what the page imports).</summary>
    /// <param name="page">Page added with <see cref="AddPage"/>.</param>
    /// <param name="control">Control to add; its docking is removed.</param>
    protected void SetPageTop(ImportSettingsPage page, Control control)
    {
        PageView view = Find(page);
        control.Dock = DockStyle.None;
        control.Margin = Scaled(0, 0, 16, 16);
        view.Top.Controls.Add(control);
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

    /// <summary>Colours a page in the navigation: amber for a warning, red for a problem that blocks.</summary>
    /// <param name="page">Page added with <see cref="AddPage"/>.</param>
    /// <param name="state">Worst state of the page.</param>
    protected void SetPageState(ImportSettingsPage page, ChecklistState state) => Find(page).Button.State = state;

    /// <summary>Puts a bar above the pages and the navigation, for example the drawing being imported.</summary>
    /// <param name="control">Content of the bar.</param>
    protected void SetHeader(Control control)
    {
        control.Dock = DockStyle.Fill;
        _header.Controls.Add(control);
        _header.Visible = true;
        _headerLine.Visible = true;
        _root.RowStyles[1] = new RowStyle(SizeType.Absolute, 1);
    }

    /// <summary>Adds an option (for example a check box) to the button bar, left of the buttons.</summary>
    /// <param name="control">The option.</param>
    protected void AddFooterOption(Control control) => _buttons.Controls.Add(control);

    /// <summary>Shows a line in the button bar, left of the buttons.</summary>
    /// <param name="text">Text; empty for none.</param>
    /// <param name="color">Text colour.</param>
    protected void SetFooterMessage(string text, Color color)
    {
        _footerMessage.Text = text;
        _footerMessage.ForeColor = color;
        _footerMessage.Font = SettingsTheme.Body;
    }

    /// <summary>
    /// Shows the problem list under the pages, at a fixed height that fits a few rows and scrolls
    /// beyond them. Call before the form is sized.
    /// </summary>
    protected void ShowProblemList()
    {
        _root.RowStyles[ProblemsRow] = new RowStyle(SizeType.Absolute, 1);
        _root.RowStyles[ProblemsRow + 1] = new RowStyle(SizeType.Absolute, _problems.PreferredListHeight);
    }

    /// <summary>
    /// Lists errors and warnings in the problem list, each row opening the page that fixes it; the
    /// list stays while a page is open, so a fix shows at once.
    /// </summary>
    /// <param name="items">State, text and page of each line, worst first.</param>
    protected void SetWarnings(IReadOnlyList<(ChecklistState State, string Text, ImportSettingsPage Page)> items) =>
        _problems.SetItems(items);

    /// <summary>Called after a page was shown.</summary>
    /// <param name="page">The page shown.</param>
    protected virtual void OnPageShown(ImportSettingsPage page)
    {
    }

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
        OnPageShown(page);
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

    /// <inheritdoc />
    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        FitToPages();
    }

    /// <summary>
    /// Sizes the dialog to its pages: as wide as the widest option group (so the groups of a page
    /// stand one under the other) and as high as the highest page, within the screen working area.
    /// </summary>
    private void FitToPages()
    {
        if (_pages.Count == 0)
            return;

        Rectangle area = Screen.FromControl(this).WorkingArea;
        int chrome = Width - ClientSize.Width;
        int widest = _pages.Max(p => p.ContentWidth);

        // Every group as wide as the widest one, so the groups standing one under the other end
        // at the same line on every page; their contents stay on the left.
        foreach (PageView view in _pages)
            view.AlignWidths(widest);

        int contentWidth = widest + _content.Padding.Horizontal + SystemInformation.VerticalScrollBarWidth;
        int width = Math.Min(area.Width, Math.Max(MinimumSize.Width, chrome + _sidebarWidth + 1 + contentWidth));
        Size = new Size(width, Size.Height);

        // Lay every page out at this width to find the highest one.
        int highest = 0;
        _content.SuspendLayout();
        foreach (PageView view in _pages)
        {
            view.Root.Visible = true;
            view.Root.BringToFront();
            _content.PerformLayout();
            view.Root.PerformLayout();
            highest = Math.Max(highest, view.ContentHeight);
            view.Root.Visible = view == _current;
        }

        _content.ResumeLayout();

        int frame = Height - _content.Height + _content.Padding.Vertical;
        int height = Math.Min(area.Height, Math.Max(MinimumSize.Height, frame + highest));
        Size = new Size(width, height);
        Location = new Point(area.Left + (area.Width - width) / 2, area.Top + (area.Height - height) / 2);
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

            Top = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.LeftToRight,
                WrapContents = true,
                AutoSize = true,
                Dock = DockStyle.Fill,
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

            Rows = new TableLayoutPanel
            {
                ColumnCount = 1,
                RowCount = 2,
                Dock = DockStyle.Top,
                AutoSize = true,
                Margin = Padding.Empty,
                Padding = Padding.Empty
            };
            Rows.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            Rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Rows.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            Rows.Controls.Add(Top, 0, 0);
            Rows.Controls.Add(Groups, 0, 1);

            // Scrolls when the groups do not fit; the groups wrap at the visible width.
            var scroller = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty };
            scroller.Controls.Add(Rows);

            // Never narrower than the widest control: scroll sideways instead of cutting it off.
            scroller.Layout += (_, _) =>
            {
                var minimum = new Size(ContentWidth, 0);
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

        public FlowLayoutPanel Top { get; }

        public FlowLayoutPanel Groups { get; }

        /// <summary>The top row and the groups below it; its height is the height of the page content.</summary>
        public TableLayoutPanel Rows { get; }

        /// <summary>Width of the widest control of the page, with its margins.</summary>
        public int ContentWidth =>
            Top.Controls.Cast<Control>().Concat(Groups.Controls.Cast<Control>())
                .Select(c => c.PreferredSize.Width + c.Margin.Horizontal)
                .DefaultIfEmpty(0)
                .Max();

        /// <summary>Makes every control of the page this wide, margins included.</summary>
        /// <param name="width">Width with the margins, usually the widest <see cref="ContentWidth"/>.</param>
        public void AlignWidths(int width)
        {
            foreach (Control control in Top.Controls.Cast<Control>().Concat(Groups.Controls.Cast<Control>()))
                control.MinimumSize = new Size(width - control.Margin.Horizontal, control.MinimumSize.Height);
        }

        /// <summary>Height of the title, the description and the content at the current width.</summary>
        public int ContentHeight
        {
            get
            {
                int[] rows = Root.GetRowHeights();
                return rows[0] + rows[1] + Rows.Height;
            }
        }
    }
}
