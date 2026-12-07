using Plan2BIM.Addin.Settings;
using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Openings;
using Plan2BIM.Core.Walls;
using Plan2BIM.Revit.Columns;
using Plan2BIM.Revit.Common;
using Plan2BIM.Revit.Floors;
using Plan2BIM.Revit.Openings;
using Plan2BIM.Revit.Walls;

namespace Plan2BIM.Addin;

/// <summary>
/// The import modules of the add-in, wired to the Revit creators. A new kind of element (for
/// example floors or rooms) is added here; the settings dialog, the import and the summary pick it
/// up without further changes.
/// </summary>
internal static class ImportModuleCatalog
{
    /// <summary>Creates the modules for one import into the document of <paramref name="context"/>.</summary>
    /// <param name="context">Revit document context used by the creators.</param>
    public static IReadOnlyList<IImportModule> Create(RevitApiDocumentContext context)
    {
        var service = new BuildingModelService(
            new RevitWallCreator(context),
            new RevitColumnCreator(context),
            openingCreator: new RevitOpeningCreator(context),
            floorCreator: new RevitFloorCreator(context));

        return new IImportModule[]
        {
            new WallImportModule(service),
            new FloorImportModule(service, rooms: context.Rooms),
            new ColumnImportModule(service),
            new OpeningImportModule(service)
        };
    }

    /// <summary>
    /// The settings sections of the modules, in display order (the level section is added by the
    /// dialog itself). A module with options adds its section here.
    /// </summary>
    /// <param name="settings">Session settings the sections read and write.</param>
    /// <param name="drawing">Analysed drawing; <c>null</c> when the dialog is opened without a drawing.</param>
    /// <param name="reloadText">Text of the button of the Layers group that reads the drawing again; <c>null</c> for no button.</param>
    /// <param name="linkImportUnits">Import Units of the link being imported, as Revit shows them; <c>null</c> for a file or when unknown.</param>
    public static IReadOnlyList<IImportSettingsSection> CreateSettingsSections(
        ImportSettings settings, AnalyzedDrawing? drawing, string? reloadText = null, string? linkImportUnits = null) =>
        new IImportSettingsSection[]
        {
            new UnitSettingsSection(settings.Units, drawing?.Analysis.Units, linkImportUnits),
            new ColumnSettingsSection(settings.Columns),
            new FloorSettingsSection(settings.Floors,
                drawing is null ? Array.Empty<string>() : FloorImportModule.FinishCodes(drawing)),
            new OpeningSettingsSection(settings.Openings,
                drawing is null ? Array.Empty<OpeningCodeUsage>() : OpeningCodeSummary.Build(drawing.Analysis.Openings)),
            new LayerSettingsSection(settings.Layers,
                drawing is null ? Array.Empty<LayerCount>() : drawing.Analysis.LayerContents, reloadText)
        };

    /// <summary>The options of the modules for the session settings (<see cref="ImportPlanContext.Options"/>).</summary>
    /// <param name="settings">Session settings.</param>
    public static ImportBag CreateModuleOptions(ImportSettings settings)
    {
        var options = new ImportBag();
        options.Set(settings.Columns.ToOptions());
        options.Set(settings.Openings.ToOptions(settings.Floors.BuildUpDepthCm * 10.0));
        options.Set(settings.Floors.ToOptions());
        return options;
    }

    /// <summary>The category check boxes of the settings dialog, with the counts of <paramref name="drawing"/>.</summary>
    /// <param name="modules">Modules of the import.</param>
    /// <param name="drawing">Analysed drawing; <c>null</c> when the dialog is opened without a drawing.</param>
    public static IReadOnlyList<ImportCategoryChoice> Choices(
        IEnumerable<IImportModule> modules, AnalyzedDrawing? drawing) =>
        modules.OrderBy(m => m.Order)
            .SelectMany(m => m.Categories.Select(c =>
                new ImportCategoryChoice(c, drawing is null ? null : m.CountInDrawing(c, drawing), drawing is null ? null : Note(c, drawing))))
            .ToList();

    /// <summary>
    /// What the analysis found about a category for the checklist: wall faces without a clear
    /// partner and wall arcs without one are skipped, so the walls row warns.
    /// </summary>
    private static ChecklistStatus? Note(ImportCategory category, AnalyzedDrawing drawing)
    {
        if (category.Key != ImportCategories.Walls.Key)
            return null;

        CenterLinePipeline.Result analysis = drawing.Analysis;
        var parts = new List<string>();
        if (analysis.AmbiguityCount > 0)
            parts.Add($"{analysis.AmbiguityCount} wall face pair{(analysis.AmbiguityCount == 1 ? " is" : "s are")} unclear");
        if (analysis.UnpairedArcs.Count > 0)
            parts.Add($"{analysis.UnpairedArcs.Count} wall arc{(analysis.UnpairedArcs.Count == 1 ? " has" : "s have")} no partner");
        return parts.Count == 0
            ? null
            : ChecklistStatus.Warning(string.Join("; ", parts) + ": these are skipped. Check the drawing there.", "some wall faces will be skipped");
    }
}
