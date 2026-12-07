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
/// Ribbon command "Import DXF/DWG": imports walls, columns, doors, windows, openings and floors from
/// a DXF or DWG drawing into the active project.
/// </summary>
/// <remarks>
/// Flow: drawing (a selected link, the link of the active view's level, the first link, or a
/// file; another can be chosen in the drawing bar of the settings) → pipeline analysis (no files are
/// written) → settings dialog, starting from the default settings (the categories of the modules of
/// <see cref="ImportModuleCatalog"/>, levels, height, column options, and the door/window codes
/// found in the drawing mapped to Revit types) → <see cref="ImportCoordinator"/> plans every module
/// (requests, elements already in the model) → creation in module order → summary dialog. All
/// elements are written in one batch transaction (<see cref="RevitImportBatch"/>): one
/// sub-transaction per element, one commit, one undo step; rolled back when nothing was created.
/// The batch runs in a transaction group: in the summary, Keep assimilates it, Back rolls it back
/// and opens the settings again.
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
            message = "Open a project. Plan2BIM does not run in the Family Editor.";
            return Result.Failed;
        }

        // The drawing is read first, so the settings can check what it contains. A linked drawing is
        // read from its file and placed where the link sits.
        UIDocument uiDocument = commandData.Application.ActiveUIDocument!;
        List<ImportSource> links = RevitLinkedDrawingReader.Read(doc).Where(l => l.CanImport).Select(ImportSource.FromLink).ToList();
        if (PickSource(uiDocument, links) is not ImportSource source)
            return Result.Cancelled;

        ImportSettings settings = ImportSettings.Session;
        var context = new RevitApiDocumentContext(doc);
        ImportCoordinator coordinator = new(ImportModuleCatalog.Create(context));
        string? baseLevelName = source.Link?.LevelName;
        ImportSettingsPage? startPage = null;
        string path;
        PlanTransform placement;
        LinkedDrawing? link;
        AnalyzedDrawing drawing;
        ImportSettingsForm settingsForm;

        // The settings are opened again after the reload button of their drawing bar (the user
        // changed the drawing and saved it in AutoCAD while choosing: the link is reloaded and the
        // file read again) and after another drawing was chosen in the bar.
        while (true)
        {
            (path, placement, link) = (source.Path, source.Placement, source.Link);
            var heightsUsed = settings.Openings.DefaultHeights;
            string mapUsed = MapKey(settings.Layers.Map);
            DrawingUnit? unitUsed = settings.Units.Unit;
            if (!TryAnalyze(path, placement, settings, out drawing, ref message))
                return Result.Failed;

            // A drawing with nothing to import, or on the user's own layer names, is shown in red
            // in the settings: the Layers page maps the names, the drawing bar picks another drawing.
            IReadOnlyList<ImportCategoryChoice> choices = ImportModuleCatalog.Choices(coordinator.Modules, drawing);
            settingsForm = new ImportSettingsForm(
                settings, doc, choices,
                ImportModuleCatalog.CreateSettingsSections(settings, drawing, reloadText: null, link?.ImportUnits),
                System.IO.Path.GetFileName(path), WallImportModule.SlabAboveMm(drawing), baseLevelName,
                new ImportSourceChoice(source, links), link is null ? "Reload drawing" : "Reload link")
            {
                StartPage = startPage
            };
            System.Windows.Forms.DialogResult result = settingsForm.ShowDialog();

            if (settingsForm.ReloadRequested)
            {
                ImportSource? chosen = settingsForm.NewSource;
                baseLevelName = chosen?.Link?.LevelName ?? settingsForm.Levels.SelectedBaseLevelName;
                startPage = settingsForm.LastPage;
                settingsForm.Dispose();
                if (chosen is not null)
                {
                    source = chosen;
                    continue;
                }

                if (link is not null)
                {
                    if (!TryReloadLink(doc, ref link, ref path, ref placement, ref message))
                        return Result.Failed;
                    long id = link!.InstanceId;
                    source = ImportSource.FromLink(link);
                    links = links.Select(l => l.Link?.InstanceId == id ? source : l).ToList();
                }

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

            // The link on screen and the elements must have the same size: its Import Units must be
            // the unit the drawing is read in.
            if (link is not null && LinkedDrawingUnits.Mismatch(link.ImportUnits, drawing.Analysis.Units) is string mismatch)
            {
                settingsForm.Dispose();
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

            // Then write, inside a group that can still be undone: the summary shows the real
            // result, and Back undoes it all and opens the settings again on the page last open.
            using var group = new TransactionGroup(doc, $"{ProductInfo.Name} Import");
            group.Start();
            if (!TryWrite(context, coordinator, out IReadOnlyList<ImportModuleResult> results, out IReadOnlyList<RevitWarningGroup> revitWarnings, ref message))
            {
                group.RollBack();
                settingsForm.Dispose();
                return Result.Failed;
            }

            uiDocument.RefreshActiveView();
            bool back = ShowSummary(path, link, drawing.Analysis, Rules(settings), results, coordinator.Skipped, revitWarnings, offerBack: true)
                        == System.Windows.Forms.DialogResult.Retry;
            if (back)
            {
                group.RollBack();
                baseLevelName = settingsForm.Levels.SelectedBaseLevelName;
                startPage = settingsForm.LastPage;
                settingsForm.Dispose();
                coordinator = new ImportCoordinator(ImportModuleCatalog.Create(context));
                continue;
            }

            group.Assimilate();
            settingsForm.Dispose();
            bool anySuccess = results.Any(r => r.Created > 0);
            return anySuccess || coordinator.Skipped.Count > 0 ? Result.Succeeded : Result.Failed;
        }
    }

    /// <summary>
    /// Writes the plan: all elements in one batch transaction (one regeneration and redraw), rolled
    /// back when nothing could be created. Sets <paramref name="message"/> when Revit fails.
    /// </summary>
    private static bool TryWrite(
        RevitApiDocumentContext context, ImportCoordinator coordinator,
        out IReadOnlyList<ImportModuleResult> results, out IReadOnlyList<RevitWarningGroup> revitWarnings, ref string message)
    {
        results = Array.Empty<ImportModuleResult>();
        revitWarnings = Array.Empty<RevitWarningGroup>();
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
                    return false;
                }

                revitWarnings = committed.Warnings;
                results = results.Select(r => r.WithCommitOutcome(
                    id => committed.WasRemoved(id, out string reason) ? $"Removed by Revit when committing: {reason}" : null,
                    committed.Notes)).ToList();
            }

            // Disposing an uncommitted batch rolls everything back.
            return true;
        }
        catch (Exception ex)
        {
            message = $"Import transaction failed: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// The drawing the settings open with; the user can switch to another one in their drawing bar.
    /// A linked drawing selected before the command; else the link on the level of the active view,
    /// else the first link; without links the file dialog opens. <c>null</c> when cancelled.
    /// </summary>
    /// <param name="uiDocument">Active document, with the selection and the active view.</param>
    /// <param name="links">The linked drawings of the project that can be imported.</param>
    private static ImportSource? PickSource(UIDocument uiDocument, IReadOnlyList<ImportSource> links)
    {
        ICollection<ElementId> selection = uiDocument.Selection.GetElementIds();
        long? selectedId = selection.Count == 1 ? selection.First().Value : null;
        if (links.FirstOrDefault(l => l.Link!.InstanceId == selectedId) is ImportSource selected)
            return selected;

        // A selected link that cannot be imported says why; the settings open on another drawing.
        if (selectedId is long id &&
            RevitLinkedDrawingReader.Read(uiDocument.Document).FirstOrDefault(l => l.InstanceId == id && !l.CanImport) is LinkedDrawing broken)
            TaskDialog.Show(ProductInfo.Name, $"{broken.Name} cannot be imported.\n\n{broken.Problem}");

        string? viewLevel = uiDocument.ActiveView?.GenLevel?.Name;
        ImportSource? link = links.FirstOrDefault(l => l.Link!.LevelName == viewLevel) ?? links.FirstOrDefault();
        if (link is not null)
            return link;

        string? path = PickDrawing();
        return path is null ? null : ImportSource.FromFile(path);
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
            message = $"The drawing could not be read: {ex.Message}";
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
    /// and errors are shown in red (<see cref="ImportSummaryForm"/>). With <c>offerBack</c> the import
    /// can still be undone: the summary offers Back (returns Retry) and Keep.
    /// </summary>
    private static System.Windows.Forms.DialogResult ShowSummary(
        string path,
        LinkedDrawing? link,
        CenterLinePipeline.Result pipe,
        LayerRules rules,
        IReadOnlyList<ImportModuleResult> results,
        IReadOnlyDictionary<ImportCategory, int> skipped,
        IReadOnlyList<RevitWarningGroup> revitWarnings,
        bool offerBack = false)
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
            ? "Import completed with overlaps"
            : allOk ? "Import completed" : "Import completed with warnings";
        using var form = new ImportSummaryForm(heading, text, offerBack);
        return form.ShowDialog();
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
