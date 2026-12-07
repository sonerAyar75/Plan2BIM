using Plan2BIM.Core.Import;

namespace Plan2BIM.Addin.Settings;

/// <summary>How far an item of the import checklist is from ready.</summary>
internal enum ChecklistState
{
    /// <summary>Checked by Plan2BIM; nothing to do.</summary>
    Ready,

    /// <summary>The import can run, but something will be left out; the user imports knowingly.</summary>
    Warning,

    /// <summary>The import cannot run until the item is fixed.</summary>
    Blocking
}

/// <summary>The state of an item of the import checklist and the line that explains it.</summary>
/// <param name="State">How far the item is from ready.</param>
/// <param name="Text">What was found, shown on the item's row.</param>
/// <param name="Summary">Short form of a warning for the line under the checklist, for example <c>14 doors will be skipped</c>; <c>null</c> to use the row title.</param>
internal sealed record class ChecklistStatus(ChecklistState State, string Text, string? Summary = null)
{
    /// <summary>A ready item.</summary>
    /// <param name="text">What was found.</param>
    public static ChecklistStatus Ready(string text) => new(ChecklistState.Ready, text);

    /// <summary>An item the import can run with, leaving something out.</summary>
    /// <param name="text">What was found and what will be left out.</param>
    /// <param name="summary">Short form for the line under the checklist.</param>
    public static ChecklistStatus Warning(string text, string? summary = null) => new(ChecklistState.Warning, text, summary);

    /// <summary>An item that must be fixed before the import.</summary>
    /// <param name="text">What is wrong and how to fix it.</param>
    /// <param name="summary">Short form, for example for the navigation.</param>
    public static ChecklistStatus Blocking(string text, string? summary = null) => new(ChecklistState.Blocking, text, summary);
}

/// <summary>
/// A settings section with a preparation row of its own in the import checklist (for example the
/// units or the layers). The row opens the section's page.
/// </summary>
internal interface IChecklistItem
{
    /// <summary>Title of the row, for example <c>Units</c>.</summary>
    string ChecklistTitle { get; }

    /// <summary>Order of the row among the preparation rows; lower first.</summary>
    int ChecklistOrder { get; }

    /// <summary>The state of the section with its current choices.</summary>
    /// <param name="context">Shared dialog context.</param>
    ChecklistStatus Check(ImportSettingsContext context);
}

/// <summary>
/// A settings section that tells the state of import categories in the checklist (for example
/// door codes without a Revit type). Categories it does not know return <c>null</c>.
/// </summary>
internal interface ICategoryChecklist
{
    /// <summary>The state of a category with the current choices; <c>null</c> when the section has nothing to say.</summary>
    /// <param name="category">Import category of a checklist row.</param>
    /// <param name="context">Shared dialog context.</param>
    ChecklistStatus? StatusOf(ImportCategory category, ImportSettingsContext context);
}
