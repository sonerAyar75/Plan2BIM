using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Openings;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The import choices of the user: which categories, the column options, the door and window
/// options and the floor options. One instance (<see cref="Session"/>) is kept for the Revit session
/// and passed to the dialogs and commands, which therefore do not depend on global state.
/// </summary>
internal sealed class ImportSettings
{
    /// <summary>The choices kept for the current Revit session.</summary>
    public static ImportSettings Session { get; } = new();

    /// <summary>Which categories are imported and whether elements already in the model are skipped.</summary>
    public ImportSelectionSettings Selection { get; } = new();

    /// <summary>Column options.</summary>
    public ColumnImportSettings Columns { get; } = new();

    /// <summary>Door, window and opening options.</summary>
    public OpeningImportSettings Openings { get; } = new();

    /// <summary>Slab and floor finish options.</summary>
    public FloorImportSettings Floors { get; } = new();

    /// <summary>The user's layer names read as Plan2BIM layers.</summary>
    public LayerImportSettings Layers { get; } = new();

    /// <summary>The unit of the drawings: automatic or chosen.</summary>
    public DrawingUnitSettings Units { get; } = new();
}
