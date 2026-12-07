using Autodesk.Revit.DB;
using Control = System.Windows.Forms.Control;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.Openings;
using Plan2BIM.Revit.Openings;
using System.Windows.Forms;

namespace Plan2BIM.Addin.Settings;

/// <summary>
/// The door, window and opening settings of <see cref="OpeningImportModule"/>: the default heights
/// and the <c>TYPE</c> code → Revit type table (<see cref="OpeningTypeMapEditor"/>). The table
/// lists only the codes of the chosen categories.
/// </summary>
internal sealed class OpeningSettingsSection : IImportSettingsSection, ICategoryChecklist
{
    private readonly OpeningImportSettings _settings;
    private readonly IReadOnlyList<OpeningCodeUsage> _usages;
    private OpeningTypeMapEditor? _editor;

    /// <summary>Creates the section.</summary>
    /// <param name="settings">Session opening settings, read for the initial state and written by <see cref="Save"/>.</param>
    /// <param name="usages">Door, window and opening codes found in the drawing; empty without a drawing.</param>
    public OpeningSettingsSection(OpeningImportSettings settings, IReadOnlyList<OpeningCodeUsage> usages)
    {
        _settings = settings;
        _usages = usages;
    }

    /// <inheritdoc />
    public ImportSettingsPage Page => ImportSettingsPage.Openings;

    /// <inheritdoc />
    public IReadOnlyList<Control> CreateControls(ImportSettingsContext context)
    {
        _editor = new OpeningTypeMapEditor(
            _settings,
            CollectTypeKeys(context.Document, BuiltInCategory.OST_Doors),
            CollectTypeKeys(context.Document, BuiltInCategory.OST_Windows),
            SelectedUsages(context),
            context.Document.GetUnits(),
            defaultsOnly: !context.DrawingLoaded);
        Refresh(context);
        return new Control[] { _editor.HeightsGroup, _editor.TypesGroup };
    }

    /// <inheritdoc />
    public void Refresh(ImportSettingsContext context)
    {
        if (_editor is null)
            return;

        bool doorsOrWindows = context.IsIncluded(ImportCategories.Doors) || context.IsIncluded(ImportCategories.Windows);
        _editor.HeightsGroup.Enabled = doorsOrWindows || context.IsIncluded(ImportCategories.EmptyOpenings);
        // Without a drawing the table edits the saved map, so it stays available.
        _editor.TypesGroup.Enabled = doorsOrWindows || !context.DrawingLoaded;
        _editor.SetUsages(SelectedUsages(context));
    }

    /// <inheritdoc />
    public bool Confirm(IWin32Window owner, ImportSettingsContext context)
    {
        if (_editor is null)
            return true;

        if (!_editor.TryReadMap(out OpeningTypeMap map, out string? error))
        {
            MessageBox.Show(owner, error, ProductInfo.Name, MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return false;
        }

        // Codes without a type are shown on the checklist; the user imports knowingly.
        return true;
    }

    /// <inheritdoc />
    /// <remarks>Doors and windows: the TYPE codes of the drawing without a Revit type, whose elements are skipped.</remarks>
    public ChecklistStatus? StatusOf(ImportCategory category, ImportSettingsContext context)
    {
        OpeningCategory? kind = category.Key == ImportCategories.Doors.Key ? OpeningCategory.Door
            : category.Key == ImportCategories.Windows.Key ? OpeningCategory.Window
            : null;
        if (_editor is null || kind is null)
            return null;

        List<OpeningCodeUsage> codes = SelectedUsages(context).Where(u => u.Category == kind).ToList();
        if (codes.Count == 0)
            return null;
        if (!_editor.TryReadMap(out OpeningTypeMap map, out string? error, commitEdit: false))
            return ChecklistStatus.Blocking(error ?? "The type table contains an error.");

        List<OpeningCodeUsage> unmapped = _editor.Unmapped(map).Where(u => u.Category == kind).ToList();
        if (unmapped.Count == 0)
            return ChecklistStatus.Ready("All TYPE codes are assigned.");

        string noun = kind == OpeningCategory.Door ? "doors" : "windows";
        int skipped = unmapped.Sum(u => u.Count);
        string names = string.Join(", ", unmapped.Take(5).Select(u => u.Code.Length == 0 ? "(no TYPE)" : u.Code)) + (unmapped.Count > 5 ? ", ..." : string.Empty);
        return ChecklistStatus.Warning(
            $"{unmapped.Count} TYPE code{(unmapped.Count == 1 ? string.Empty : "s")} {(unmapped.Count == 1 ? "has" : "have")} no Revit type ({names}). {skipped} {noun} will not be created.",
            $"{skipped} {noun} will not be created");
    }

    /// <inheritdoc />
    public void Save()
    {
        if (_editor is null)
            return;

        if (_editor.TryReadMap(out OpeningTypeMap map, out _))
            _settings.TypeMap = map;
        _settings.DoorHeightCm = _editor.DoorHeightCm;
        _settings.WindowHeightCm = _editor.WindowHeightCm;
        _settings.WindowSillCm = _editor.WindowSillCm;
        _settings.EmptyOpeningHeightCm = _editor.EmptyOpeningHeightCm;
    }

    /// <summary>
    /// The drawing codes of the categories chosen for import: doors and windows that are not imported
    /// need no Revit type, so they are not listed in the table nor checked for a type.
    /// </summary>
    private IReadOnlyList<OpeningCodeUsage> SelectedUsages(ImportSettingsContext context) =>
        _usages.Where(u => context.IsIncluded(OpeningImportModule.CategoryOf(u.Category))).ToList();

    /// <summary>Loaded family types of a category as <c>Family::Type</c> keys, sorted by name.</summary>
    private static IReadOnlyList<string> CollectTypeKeys(Document document, BuiltInCategory category) =>
        new FilteredElementCollector(document)
            .OfClass(typeof(FamilySymbol))
            .OfCategory(category)
            .Cast<FamilySymbol>()
            .OrderBy(s => s.FamilyName, StringComparer.OrdinalIgnoreCase)
            .ThenBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
            .Select(s => OpeningTypeKey.Format(s.FamilyName, s.Name))
            .ToList();
}
