using System.Drawing;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>Colours, fonts and button styles of the settings dialogs, so they look alike.</summary>
internal static class SettingsTheme
{
    /// <summary>Accent colour: selected page, primary button.</summary>
    public static Color Accent { get; } = Color.FromArgb(0, 103, 192);

    /// <summary>Accent colour under the mouse.</summary>
    public static Color AccentHover { get; } = Color.FromArgb(0, 84, 158);

    /// <summary>Background of the pages and the header.</summary>
    public static Color Surface { get; } = Color.White;

    /// <summary>Background of the navigation and the button bar.</summary>
    public static Color Sidebar { get; } = Color.FromArgb(243, 244, 246);

    /// <summary>Navigation item under the mouse.</summary>
    public static Color SidebarHover { get; } = Color.FromArgb(230, 232, 236);

    /// <summary>Lines between the parts of the dialog.</summary>
    public static Color Border { get; } = Color.FromArgb(220, 223, 228);

    /// <summary>Main text.</summary>
    public static Color Text { get; } = Color.FromArgb(32, 33, 36);

    /// <summary>Secondary text: descriptions, details.</summary>
    public static Color MutedText { get; } = Color.FromArgb(95, 102, 112);

    /// <summary>Warnings and errors: the problem sections of the import summary.</summary>
    public static Color Danger { get; } = Color.FromArgb(196, 43, 28);

    /// <summary>Text of warnings: the import runs, but leaves something out.</summary>
    public static Color Warning { get; } = Color.FromArgb(157, 93, 0);

    /// <summary>Background of a navigation item with a warning.</summary>
    public static Color WarningBack { get; } = Color.FromArgb(255, 244, 214);

    /// <summary>Background of a navigation item with a problem that blocks the import.</summary>
    public static Color DangerBack { get; } = Color.FromArgb(253, 231, 228);

    /// <summary>Text of the controls.</summary>
    public static Font Body { get; } = new("Segoe UI", 9f);

    /// <summary>Emphasised text: selected page, primary button.</summary>
    public static Font BodyStrong { get; } = new("Segoe UI Semibold", 9f);

    /// <summary>Details under the navigation titles.</summary>
    public static Font Small { get; } = new("Segoe UI", 8f);

    /// <summary>Title above a page.</summary>
    public static Font PageTitle { get; } = new("Segoe UI Semibold", 13f);

    /// <summary>Title of the dialog header.</summary>
    public static Font HeaderTitle { get; } = new("Segoe UI Semibold", 15f);

    /// <summary>Styles the button that confirms the dialog.</summary>
    /// <param name="button">Button to style.</param>
    public static void StylePrimary(Button button)
    {
        StyleBase(button);
        button.BackColor = Accent;
        button.ForeColor = Color.White;
        button.Font = BodyStrong;
        button.FlatAppearance.BorderSize = 0;
        button.FlatAppearance.MouseOverBackColor = AccentHover;
        button.FlatAppearance.MouseDownBackColor = AccentHover;
    }

    /// <summary>Styles a secondary button (cancel).</summary>
    /// <param name="button">Button to style.</param>
    public static void StyleSecondary(Button button)
    {
        StyleBase(button);
        button.BackColor = Surface;
        button.ForeColor = Text;
        button.FlatAppearance.BorderColor = Border;
        button.FlatAppearance.BorderSize = 1;
        button.FlatAppearance.MouseOverBackColor = SidebarHover;
    }

    private static void StyleBase(Button button)
    {
        button.FlatStyle = FlatStyle.Flat;
        button.AutoSize = true;
        button.Padding = new Padding(14, 3, 14, 3);
        button.MinimumSize = new Size(button.LogicalToDeviceUnits(100), button.LogicalToDeviceUnits(32));
        button.Cursor = Cursors.Hand;
        button.UseVisualStyleBackColor = false;
    }
}
