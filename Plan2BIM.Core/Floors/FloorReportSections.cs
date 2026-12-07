using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>The summary sections of the floor import: slab steps, issues and level marks.</summary>
internal static class FloorReportSections
{
    /// <summary>The summary section of the slab steps: each step, how far it drops, what gave the drop and its area.</summary>
    public static IEnumerable<ImportReportSection> StepSection(IReadOnlyList<SlabStepPlan> steps, bool slabs)
    {
        if (steps.Count == 0 || !slabs)
            yield break;

        yield return new ImportReportSection("Slab steps", steps.Count, steps.Select(s =>
            $"{s.Step.Id} in slab {s.Parent.Id} ({s.Step.SourceLayer}): {Math.Abs(s.DropMm) / 10.0:0.#} cm " +
            $"{(s.DropMm < 0 ? "lower" : "higher")} ({s.Source}), {s.Step.Boundary.Area / 1e6:0.00} m².").ToList(),
            ImportReportSeverity.Info);
    }

    /// <summary>The errors and warnings as summary sections, grouped by issue code with up to five drawing locations each.</summary>
    public static IReadOnlyList<ImportReportSection> IssueSections(IReadOnlyList<FloorIssue> issues)
    {
        var sections = new List<ImportReportSection>();
        AddSection(sections, "Floor outlines not imported", issues.Where(i => i.Severity == FloorIssueSeverity.Error).ToList(), ImportReportSeverity.Error);
        AddSection(sections, "Floor warnings", issues.Where(i => i.Severity == FloorIssueSeverity.Warning).ToList(), ImportReportSeverity.Warning);
        return sections;
    }

    /// <summary>
    /// Adds a section of issues, grouped by issue code (at most <see cref="FloorImportModule.MaxListedIssueGroups"/>
    /// groups) with up to five drawing locations each; nothing when there are no issues.
    /// </summary>
    public static void AddSection(List<ImportReportSection> sections, string title, IReadOnlyList<FloorIssue> issues, ImportReportSeverity severity)
    {
        if (issues.Count == 0)
            return;

        List<string> lines = issues.GroupBy(i => i.Code).Take(FloorImportModule.MaxListedIssueGroups).Select(group =>
        {
            string where = string.Join(", ", group.Take(5).Select(i => $"({i.LocationMm.X:F0}, {i.LocationMm.Y:F0})"));
            string more = group.Count() > 5 ? $", +{group.Count() - 5} more" : string.Empty;
            return $"{group.Key} at {where}{more}: {group.First().Message}";
        }).ToList();

        sections.Add(new ImportReportSection(title, issues.Count, lines, severity));
    }

    /// <summary>
    /// Reports the storey datum of the level marks, the areas off it and the marks that stand in no
    /// finish area.
    /// </summary>
    public static void ReportLevels(RoomFinishWork work, IReadOnlyList<RoomFinishAssignment> rooms, List<ImportReportSection> sections)
    {
        IReadOnlyList<LevelMark> marks = work.Interpretation.LevelMarks;
        if (marks.Count == 0 || work.Interpretation.LevelDatumMm is not double datum)
            return;

        var areas = work.Interpretation.Finishes
            .Select(f => (Name: $"Finish {f.Finish.Id} ({f.Finish.SourceLayer})", f.Finish.Boundary, f.BuildUp))
            .Concat(work.Interpretation.RaisedFloors.Select(r => (Name: $"Raised floor {r.Name}", r.Top.Boundary,
                BuildUp: work.BuildUp.ForFinish(r.Top.FinishThicknessMm, r.LevelOffsetMm, r.Step?.Step.TopOffsetMm ?? r.LevelOffsetMm))))
            .Concat(work.Interpretation.Ramps.Select(r => (Name: $"Ramp {r.Name}", Boundary: new FloorBoundary(r.Area.Loop),
                BuildUp: work.BuildUp.ForFinish(10, r.HighOffsetMm, r.HighOffsetMm))))
            .Concat(rooms.Select(r => (Name: $"Room {r.Room.Id}" + (r.RoomName.Length > 0 ? $" ({r.RoomName})" : string.Empty),
                r.Room.Boundary, r.Finish.BuildUp)))
            .ToList();

        var lines = new List<string>
        {
            $"Finished floor of the storey: {LevelMarkParser.Format(datum)} (the level written most often, of {marks.Count} level mark(s))."
        };
        foreach (var area in areas.Where(a => Math.Abs(a.BuildUp.LevelOffsetMm) > 1e-6))
        {
            double offset = area.BuildUp.LevelOffsetMm;
            lines.Add($"{area.Name}: {LevelMarkParser.Format(datum + offset)}, {Math.Abs(offset) / 10.0:0.#} cm " +
                      $"{(offset > 0 ? "higher" : "lower")}; screed {area.BuildUp.ScreedThicknessMm / 10.0:0.#} cm.");
        }

        List<LevelMark> unused = marks.Where(m => !areas.Any(a => a.Boundary.Contains(m.PositionMm, 1.0))).ToList();
        sections.Add(new ImportReportSection("Level marks", lines.Count - 1, lines, ImportReportSeverity.Info));
        AddSection(sections, "Level mark warnings", unused.Select(m => FloorIssue.Warning(
            FloorIssueCode.LevelMarkOutsideFinishes, m.Handle, m.PositionMm,
            $"Level mark {m.Text} ({m.SourceLayer}) stands in no finish area and was not used.")).ToList(), ImportReportSeverity.Warning);
    }
}
