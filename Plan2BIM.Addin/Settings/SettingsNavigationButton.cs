using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// An item of the page navigation of <see cref="PagedSettingsForm"/>: the page title and a detail
/// line under it (for example what the page imports). The selected item has the page background
/// and an accent bar on its left.
/// </summary>
internal sealed class SettingsNavigationButton : Button
{
    private string _detail = string.Empty;
    private bool _selected;
    private bool _hover;
    private ChecklistState _state;

    /// <summary>Creates the item.</summary>
    /// <param name="title">Page title.</param>
    public SettingsNavigationButton(string title)
    {
        Text = title;
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        Cursor = Cursors.Hand;
        Margin = new Padding(0, 0, 0, 2);
        Height = SettingsTheme.BodyStrong.Height + SettingsTheme.Small.Height + LogicalToDeviceUnits(20);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
    }

    /// <summary>Line under the title; empty for none.</summary>
    public string Detail
    {
        get => _detail;
        set
        {
            _detail = value ?? string.Empty;
            Invalidate();
        }
    }

    /// <summary>Worst state of the page: amber or red background and detail line for a warning or a problem.</summary>
    public ChecklistState State
    {
        get => _state;
        set
        {
            if (_state == value)
                return;
            _state = value;
            Invalidate();
        }
    }

    /// <summary>Whether this is the page shown.</summary>
    public bool Selected
    {
        get => _selected;
        set
        {
            _selected = value;
            AccessibleDescription = value ? "Selected" : null;
            Invalidate();
        }
    }

    /// <inheritdoc />
    protected override bool ShowFocusCues => false;

    /// <inheritdoc />
    protected override void OnMouseEnter(EventArgs e)
    {
        _hover = true;
        Invalidate();
        base.OnMouseEnter(e);
    }

    /// <inheritdoc />
    protected override void OnMouseLeave(EventArgs e)
    {
        _hover = false;
        Invalidate();
        base.OnMouseLeave(e);
    }

    /// <inheritdoc />
    protected override void OnGotFocus(EventArgs e)
    {
        Invalidate();
        base.OnGotFocus(e);
    }

    /// <inheritdoc />
    protected override void OnLostFocus(EventArgs e)
    {
        Invalidate();
        base.OnLostFocus(e);
    }

    /// <inheritdoc />
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(_selected ? SettingsTheme.Surface
            : _state == ChecklistState.Blocking ? SettingsTheme.DangerBack
            : _state == ChecklistState.Warning ? SettingsTheme.WarningBack
            : _hover ? SettingsTheme.SidebarHover : SettingsTheme.Sidebar);

        int bar = LogicalToDeviceUnits(3);
        int inset = LogicalToDeviceUnits(8);
        if (_selected)
        {
            using var accent = new SolidBrush(SettingsTheme.Accent);
            g.FillRectangle(accent, 0, inset, bar, Height - 2 * inset);
        }
        else if (_state != ChecklistState.Ready)
        {
            using var edge = new SolidBrush(_state == ChecklistState.Blocking ? SettingsTheme.Danger : SettingsTheme.Warning);
            g.FillRectangle(edge, 0, inset, bar, Height - 2 * inset);
        }

        int left = LogicalToDeviceUnits(16);
        int width = Width - left - LogicalToDeviceUnits(8);
        int titleHeight = SettingsTheme.BodyStrong.Height;
        int detailHeight = _detail.Length > 0 ? SettingsTheme.Small.Height : 0;
        int top = (Height - titleHeight - detailHeight) / 2;

        TextRenderer.DrawText(g, Text, _selected ? SettingsTheme.BodyStrong : SettingsTheme.Body,
            new Rectangle(left, top, width, titleHeight),
            _selected ? SettingsTheme.Accent : SettingsTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);

        if (detailHeight > 0)
        {
            TextRenderer.DrawText(g, _detail, SettingsTheme.Small,
                new Rectangle(left, top + titleHeight, width, detailHeight),
                _state == ChecklistState.Blocking ? SettingsTheme.Danger : _state == ChecklistState.Warning ? SettingsTheme.Warning : SettingsTheme.MutedText,
                TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        }

        if (Focused && ShowKeyboardCues)
            ControlPaint.DrawFocusRectangle(g, new Rectangle(2, 2, Width - 4, Height - 4));
    }
}
