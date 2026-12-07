using Autodesk.Revit.Attributes;
using Autodesk.Revit.DB;
using Autodesk.Revit.UI;
using Plan2BIM.Addin.Settings;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Import;
using Plan2BIM.Core.Layers;
using Plan2BIM.Core.Walls;
using Plan2BIM.Revit.Common;
using Plan2BIM.Revit.Import;
using Plan2BIM.Revit.Links;

namespace Plan2BIM.Addin;

/// <summary>
/// Ribbon command "Import DXF/DWG": imports walls, columns, doors, windows and openings from a DXF or DWG drawing
/// into the active project.
/// </summary>
/// <remarks>
/// Flow: drawing file selection → pipeline analysis (no files are written) → settings dialog (the
/// categories of the modules of <see cref="ImportModuleCatalog"/>, levels, height, column options,
/// and the door/window codes found in the drawing mapped to Revit types) → <see cref="ImportCoordinator"/>
/// plans every module (requests, elements already in the model) → creation in module order →
/// summary dialog. All elements are written in one batch transaction (<see cref="RevitImportBatch"/>):
/// one sub-transaction per element, one commit, one undo step; rolled back when nothing was created.
/// </remarks>
[Transaction(TransactionMode.Manual)]
public sealed class ImportDrawingCommand : IExternalCommand
{
    /// <summary>Default family/type key for rectangular columns.</summary>
    private const string RectangularColumnFamily = "M_Rectangular Column";
    /// <summary>Maximum number of ambiguity and failure groups listed in the summary.</summary>
    private const int MaxListedItems = 8;

    /// <summary>Runs the import.</summary>
    /// <param name="commandData">Revit command context.</param>
    /// <param name="message">Error message shown by Revit when the command fails.</param>
    /// <param name="elements">Unused.</param>
    /// <returns><see cref="Result.Succeeded"/> when at least one element was created.</returns>
    public Result Execute(ExternalCommandData commandData, ref string message, ElementSet elements)
    {
        Document? doc = commandData.Application.ActiveUIDocument?.Document;
        if (doc is null || doc.IsFamilyDocument)
        {
            message = "Open a project document first (not a family).";
            return Result.Failed;
        }

        // The drawing is read first, so the settings dialog can list the opening codes it contains.
        // A linked drawing is read from its file and placed where the link sits.
        if (PickSource(commandData.Application.ActiveUIDocument!) is not (string path, PlanTransform placement, var link))
            return Result.Cancelled;

        ImportSettings settings = ImportSettings.Session;
        var context = new RevitApiDocumentContext(doc);
        var coordinator = new ImportCoordinator(ImportModuleCatalog.Create(context));
        string? baseLevelName = link?.LevelName;
        bool reloaded = false;
        AnalyzedDrawing drawing;
        ImportSettingsForm settingsForm;

        // The settings dialog is opened again after its reload button: the user changed the drawing
        // (and saved it in AutoCAD) while choosing, so the link is reloaded and the file read again.
        while (true)
        {
            var heightsUsed = settings.Openings.DefaultHeights;
            string mapUsed = MapKey(settings.Layers.Map);
            DrawingUnit? unitUsed = settings.Units.Unit;
            if (!TryAnalyze(path, placement, settings, out drawing, ref message))
                return Result.Failed;

            IReadOnlyList<ImportCategoryChoice> choices = ImportModuleCatalog.Choices(coordinator.Modules, drawing);

            // A drawing on the user's own layer names reads as empty until the Layers group of the General page maps them.
            IReadOnlyList<LayerCount> unread = LayerReport.Unread(drawing.Analysis.LayerContents, Rules(settings));
            if (!reloaded && choices.All(c => c.Count == 0))
            {
                string counts = $"Wall lines: {drawing.Analysis.WallLineCount}, face pairs: {drawing.Analysis.PairCount}, ambiguities: {drawing.Analysis.AmbiguityCount}, columns: {drawing.Analysis.ColumnCount}.";
                if (unread.Count == 0)
                {
                    TaskDialog.Show(ProductInfo.Name, $"Nothing to import from this drawing.\n{counts}");
                    return Result.Cancelled;
                }

                TaskDialog.Show(ProductInfo.Name,
                    "Nothing found on Plan2BIM layers. In the Layers group of the General page, choose what " +
                    "each layer of the drawing is read as.\n" +
                    $"Layers not read: {string.Join(", ", unread.Take(MaxListedItems).Select(u => u.Layer))}{(unread.Count > MaxListedItems ? ", ..." : string.Empty)}");
            }

            settingsForm = new ImportSettingsForm(
                settings, doc, choices,
                ImportModuleCatalog.CreateSettingsSections(settings, drawing, link is null ? "Reload drawing" : "Reload link", link?.ImportUnits),
                System.IO.Path.GetFileName(path), WallImportModule.SlabAboveMm(drawing), baseLevelName)
            {
                StartPage = reloaded ? ImportSettingsPage.General : null
            };
            System.Windows.Forms.DialogResult result = settingsForm.ShowDialog();

            if (settingsForm.ReloadRequested)
            {
                baseLevelName = settingsForm.Levels.SelectedBaseLevelName;
                settingsForm.Dispose();
                if (link is not null && !TryReloadLink(doc, ref link, ref path, ref placement, ref message))
                    return Result.Failed;
                reloaded = true;
                continue;
            }

            if (result != System.Windows.Forms.DialogResult.OK)
            {
                settingsForm.Dispose();
                return Result.Cancelled;
            }

            // Default heights only matter for blocks without height attributes, and the layer map
            // decides what the readers see; re-read when either changed.
            bool reread = settings.Openings.DefaultHeights != heightsUsed || MapKey(settings.Layers.Map) != mapUsed || settings.Units.Unit != unitUsed;
            if (reread && !TryAnalyze(path, placement, settings, out drawing, ref message))
            {
                settingsForm.Dispose();
                return Result.Failed;
            }

            break;
        }

        using var dialog = settingsForm;

        // The link on screen and the elements must have the same size: its Import Units must be
        // the unit the drawing is read in.
        if (link is not null && LinkedDrawingUnits.Mismatch(link.ImportUnits, drawing.Analysis.Units) is string mismatch)
        {
            TaskDialog.Show(ProductInfo.Name, mismatch);
            return Result.Cancelled;
        }

        var session = new ImportSessionOptions(
            baseLevelName: settingsForm.Levels.SelectedBaseLevelName,
            defaultHeightMm: settingsForm.Levels.UnconnectedHeightMm,
            defaultColumnTypeKey: RectangularColumnFamily,
            columnsAreStructural: false,
            topLevelName: settingsForm.Levels.SelectedTopLevelName);

        ImportBag options = ImportModuleCatalog.CreateModuleOptions(settings);
        options.Set(new WallImportOptions(settingsForm.Levels.SlabAboveMm ?? 0));

        // Compute first: every module builds its requests and sets aside what is already in the
        // model (existing walls also host the new doors and windows). Nothing is written yet.
        coordinator.Plan(new ImportPlanContext(
            drawing, session, new ExistingElementMatcher(RevitExistingElementReader.Read(doc)),
            settingsForm.IncludedCategoryKeys, settingsForm.SkipExisting, options));

        IReadOnlyList<ImportModuleResult> results = Array.Empty<ImportModuleResult>();
        IReadOnlyList<RevitWarningGroup> revitWarnings = Array.Empty<RevitWarningGroup>();

        // Then write: all elements in one batch transaction (one regeneration and redraw, one undo
        // step), rolled back when nothing could be created.
        try
        {
            using RevitImportBatch batch = context.BeginBatch($"{ProductInfo.Name} Import");
            results = coordinator.Create(batch.Regenerate);

            if (results.Any(r => r.Created > 0))
            {
                RevitBatchResult committed = batch.Commit();
                if (!committed.Committed)
                {
                    message = "Revit could not commit the import; nothing was created.";
                    return Result.Failed;
                }

                revitWarnings = committed.Warnings;
                results = results.Select(r => r.WithCommitOutcome(
                    id => committed.WasRemoved(id, out string reason) ? $"Removed by Revit when committing: {reason}" : null,
                    committed.Notes)).ToList();
            }

            // Disposing an uncommitted batch rolls everything back.
        }
        catch (Exception ex)
        {
            message = $"Import transaction failed: {ex.Message}";
            return Result.Failed;
        }

        ShowSummary(path, link, drawing.Analysis, Rules(settings), results, coordinator.Skipped, revitWarnings);
        bool anySuccess = results.Any(r => r.Created > 0);
        return anySuccess || coordinator.Skipped.Count > 0 ? Result.Succeeded : Result.Failed;
    }

    /// <summary>
    /// Asks where the drawing comes from. A linked drawing selected before the command is used as
    /// it is; with linked drawings in the project the source dialog lets the user choose one or a
    /// file on disk; without links the file dialog opens. <c>null</c> when cancelled.
    /// </summary>
    private static (string Path, PlanTransform Placement, LinkedDrawing? Link)? PickSource(UIDocument uiDocument)
    {
        IReadOnlyList<LinkedDrawing> links = RevitLinkedDrawingReader.Read(uiDocument.Document);
        ICollection<ElementId> selection = uiDocument.Selection.GetElementIds();
        long? selectedId = selection.Count == 1 ? selection.First().Value : null;
        LinkedDrawing? chosen = links.FirstOrDefault(l => l.InstanceId == selectedId && l.CanImport);

        if (chosen is null && links.Count > 0)
        {
            using var form = new ImportSourceForm(links, selectedId);
            if (form.ShowDialog() != System.Windows.Forms.DialogResult.OK)
                return null;
            chosen = form.SelectedLink;
        }

        if (chosen is not null)
            return (chosen.Path!, chosen.Placement!, chosen);

        string? path = PickDrawing();
        return path is null ? null : (path, PlanTransform.Identity, null);
    }

    /// <summary>Runs the pipeline analysis with the current opening defaults; sets <paramref name="message"/> on failure.</summary>
    private static bool TryAnalyze(string path, PlanTransform placement, ImportSettings settings, out AnalyzedDrawing result, ref string message)
    {
        try
        {
            result = new CenterLinePipeline(settings.Openings.CreateRegistry(), Rules(settings)) { Unit = settings.Units.Unit }.AnalyzeDrawing(path, placement);
            return true;
        }
        catch (Exception ex)
        {
            result = null!;
            message = $"Reading the drawing failed: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// Reloads a linked drawing in Revit and reads its link again (file, level, placement). When
    /// Revit cannot reload it, the user is told and the file is still read again: the import
    /// reads the file, not what Revit shows. Fails when the link can no longer be imported.
    /// </summary>
    private static bool TryReloadLink(Document doc, ref LinkedDrawing? link, ref string path, ref PlanTransform placement, ref string message)
    {
        long id = link!.InstanceId;
        if (!RevitLinkedDrawingReloader.TryReload(doc, id, out string? problem))
            TaskDialog.Show(ProductInfo.Name, $"{problem}\nThe drawing is read again from its file; Revit may still show the old one.");

        LinkedDrawing? current = RevitLinkedDrawingReader.Read(doc).FirstOrDefault(l => l.InstanceId == id);
        if (current is null || !current.CanImport)
        {
            message = current?.Problem ?? "The linked drawing is no longer in the project.";
            return false;
        }

        link = current;
        path = current.Path!;
        placement = current.Placement!;
        return true;
    }

    /// <summary>The Plan2BIM layer rules with the user's layer map.</summary>
    private static LayerRules Rules(ImportSettings settings) => LayerRules.Default with { Map = settings.Layers.Map };

    /// <summary>The rules of a layer map as text, to tell whether the dialog changed them.</summary>
    private static string MapKey(LayerMap map) => string.Join("\n", map.Rules.Select(r => r.ToString()));

    /// <summary>Asks the user for a DXF or DWG file; returns <c>null</c> when cancelled.</summary>
    private static string? PickDrawing()
    {
        using var dialog = new System.Windows.Forms.OpenFileDialog
        {
            Title = "Select DXF or DWG file",
            Filter = "DXF or DWG files (*.dxf;*.dwg)|*.dxf;*.dwg|DXF files (*.dxf)|*.dxf|DWG files (*.dwg)|*.dwg|All files (*.*)|*.*",
            CheckFileExists = true
        };

        return dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK ? dialog.FileName : null;
    }

    /// <summary>
    /// Shows the import summary: what each module created, elements already in the model, Revit's
    /// overlap warnings, skipped ambiguous wall faces, failures and notes per module, the sections
    /// of the modules (for example opening marker warnings) and the other Revit warnings. Warnings
    /// and errors are shown in red (<see cref="ImportSummaryForm"/>).
    /// </summary>
    private static void ShowSummary(
        string path,
        LinkedDrawing? link,
        CenterLinePipeline.Result pipe,
        LayerRules rules,
        IReadOnlyList<ImportModuleResult> results,
        IReadOnlyDictionary<ImportCategory, int> skipped,
        IReadOnlyList<RevitWarningGroup> revitWarnings)
    {
        var text = new SummaryText();
        text.Add($"{System.IO.Path.GetExtension(path).TrimStart('.').ToUpperInvariant()}: {System.IO.Path.GetFileName(path)}");
        text.Add(pipe.Units.Describe() + ".");
        if (pipe.Units.Warning is string unitWarning)
            text.Add(unitWarning, SummaryLineStyle.Problem);
        if (link is not null)
        {
            text.Add($"Linked drawing on {link.LevelName ?? "no level"}, placed as the link: {link.Placement}.");
            foreach (string note in link.Notes)
                text.Add(note);
        }
        if (pipe.SkippedEntities.Count > 0)
            text.Add("Not read from the drawing (not used by the import): " +
                     string.Join(", ", pipe.SkippedEntities.OrderBy(s => s.Key).Select(s => $"{s.Key} x{s.Value}")) + ".");
        text.Add($"Wall lines: {pipe.WallLineCount}, face pairs: {pipe.PairCount}, wall solids: {pipe.WallSolidCount}" +
                 (pipe.CurvedWallCount > 0 ? $", curved walls: {pipe.CurvedWallCount}" : string.Empty));
        foreach (ImportModuleResult r in results.Where(r => r.Included))
            text.Add($"{r.Name} created: {r.Created} / {r.Entries.Count}{(r.CountSuffix is null ? string.Empty : " " + r.CountSuffix)}");

        if (skipped.Count > 0)
        {
            text.Add();
            string list = string.Join(", ", skipped.Select(s => $"{s.Value} {s.Key.Name.ToLowerInvariant()}"));
            text.Add($"Already in the model, not created again: {list}.");
        }

        IReadOnlyList<RevitWarningGroup> overlapWarnings =
            revitWarnings.Where(w => w.Kind == RevitWarningKind.Overlap).ToList();
        bool overlaps = overlapWarnings.Count > 0;
        if (overlaps)
        {
            text.Add();
            text.Add("Revit reports overlapping or duplicate elements. The drawing may already have been " +
                     "imported at this place. Undo (Ctrl+Z) removes this whole import in one step.",
                SummaryLineStyle.Problem);
            AddRevitWarnings(text, overlapWarnings, "Overlaps");
        }

        if (pipe.MappedLayers.Count > 0)
        {
            text.Section($"Layers read through the layer map ({pipe.MappedLayers.Count}):", problem: false);
            foreach (LayerMapping m in pipe.MappedLayers.Take(MaxListedItems))
                text.Item($"{m.Source} → {m.Target} ({m.EntityCount})", problem: false);
            if (pipe.MappedLayers.Count > MaxListedItems)
                text.Item($"+{pipe.MappedLayers.Count - MaxListedItems} more", problem: false);
        }

        IReadOnlyList<LayerCount> unread = LayerReport.Unread(pipe.LayerContents, rules);
        if (unread.Count > 0)
        {
            text.Section($"Layers with drawing not read ({unread.Count}):", problem: true);
            text.Item(string.Join(" · ", unread.Select(u => $"{u.Layer} ({u.Count})")), problem: true);
        }

        if (pipe.AmbiguityCount > 0)
        {
            text.Section($"Ambiguous face pairs skipped ({pipe.AmbiguityCount}):", problem: true);
            foreach (string a in pipe.Ambiguities.Take(MaxListedItems))
                text.Item(a, problem: true);
        }

        if (pipe.UnpairedArcs.Count > 0)
        {
            text.Section($"Wall arcs ignored ({pipe.UnpairedArcs.Count}):", problem: true);
            foreach (string a in pipe.UnpairedArcs.Take(MaxListedItems))
                text.Item(a, problem: true);
        }

        foreach (ImportModuleResult r in results)
        {
            AddResults(text, $"{r.Name} failed", r.Entries.Where(e => !e.Success).Select(e => (e.RequestId, e.Message)).ToList(), problem: true);
            AddResults(text, r.NoteTitle, r.Entries.Where(e => e.Success && e.Message is not null).Select(e => (e.RequestId, e.Message)).ToList(), problem: false);
            foreach (ImportReportSection section in r.Sections)
            {
                bool problem = section.Severity != ImportReportSeverity.Info;
                text.Section($"{section.Title} ({section.Count}):", problem);
                foreach (string line in section.Lines)
                    text.Item(line, problem);
            }
        }

        AddRevitWarnings(text, revitWarnings.Where(w => w.Kind == RevitWarningKind.Other).ToList(),
            "Other Revit warnings");

        bool allOk = !overlaps && results.All(r => r.IsComplete);
        string heading = overlaps
            ? "Import finished: elements overlap existing elements"
            : allOk ? "Import finished" : "Import finished with issues";
        using var form = new ImportSummaryForm(heading, text);
        form.ShowDialog();
    }

    /// <summary>Adds a titled section of Revit warnings, in red: text, how often, and how many elements.</summary>
    private static void AddRevitWarnings(SummaryText text, IReadOnlyList<RevitWarningGroup> warnings, string title)
    {
        if (warnings.Count == 0)
            return;

        text.Section($"{title} ({warnings.Sum(w => w.Count)}):", problem: true);
        foreach (RevitWarningGroup w in warnings.Take(MaxListedItems))
            text.Item($"{w.Text} ({w.Count}x, {w.ElementCount} elements)", problem: true);
        if (warnings.Count > MaxListedItems)
            text.Item($"+{warnings.Count - MaxListedItems} more kinds", problem: true);
    }

    /// <summary>
    /// Adds a titled section that groups results by message and lists up to five request ids per
    /// message; in red for failures, plain for notes.
    /// </summary>
    private static void AddResults(
        SummaryText text, string title, IReadOnlyList<(string Id, string? Message)> entries, bool problem)
    {
        if (entries.Count == 0)
            return;

        text.Section($"{title} ({entries.Count}):", problem);
        foreach (var group in entries.GroupBy(f => f.Message ?? "(no message)").Take(MaxListedItems))
        {
            string ids = string.Join(", ", group.Select(g => g.Id).Take(5));
            string more = group.Count() > 5 ? $", +{group.Count() - 5} more" : string.Empty;
            text.Item($"[{ids}{more}] {group.Key}", problem);
        }
    }
}
