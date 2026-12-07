using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Import;

namespace Plan2BIM.Core.Floors;

/// <summary>Creates the thresholds of the doorways, with the finish of a side or the fixed threshold finish.</summary>
internal sealed class ThresholdCreator : FloorPartCreator
{
    /// <summary>Creates the creator.</summary>
    /// <param name="service">Validates the requests and calls the host creators.</param>
    public ThresholdCreator(BuildingModelService service)
        : base(service)
    {
    }

    /// <summary>
    /// Creates the thresholds of the doorways: each takes the fixed threshold finish, or the finish
    /// of the room on its swing side (a drawn finish or a room given one by its label), or of the
    /// other side. Doorways without a finish on either side get none.
    /// </summary>
    public void Create(
        RoomFinishWork work, IReadOnlyList<RoomFinishAssignment> rooms,
        List<FloorCreationResult> results, List<ImportReportSection> sections)
    {
        if (work.Doorways.Count == 0)
            return;

        (string Code, double ThicknessMm)? FinishAt(Vector2 point)
        {
            FloorFinishPlan? drawn = work.Interpretation.Finishes.FirstOrDefault(f => f.Finish.Boundary.Contains(point));
            if (drawn is not null)
                return (drawn.Finish.Code, drawn.Finish.FinishThicknessMm);
            RoomFinishAssignment? room = rooms.FirstOrDefault(r => r.Room.Boundary.Contains(point));
            return room is null ? null : (room.Finish.Label.Code, room.Finish.Label.FinishThicknessMm);
        }

        // A threshold lies at the level of the side whose finish it takes (the swing side first).
        double LevelAt(Vector2 point) =>
            work.Interpretation.Finishes.FirstOrDefault(f => f.Finish.Boundary.Contains(point))?.BuildUp.LevelOffsetMm
            ?? rooms.FirstOrDefault(r => r.Room.Boundary.Contains(point))?.Finish.BuildUp.LevelOffsetMm
            ?? 0;

        var planned = new List<(ThresholdModel Doorway, string Code, FloorBuildUp BuildUp)>();
        var lines = new List<string>();
        int bare = 0;
        foreach (ThresholdModel doorway in work.Doorways)
        {
            (string Code, double ThicknessMm)? finish = ThresholdPlanner.FinishOf(doorway, FinishAt, work.ThresholdFinish);
            if (finish is null)
            {
                bare++;
                continue;
            }

            if (!(finish.Value.ThicknessMm > 0))
            {
                lines.Add($"{doorway.OpeningId}: the threshold finish {finish.Value.Code} has no thickness; no threshold.");
                continue;
            }

            Vector2 side = FinishAt(doorway.SwingPointMm) is not null ? doorway.SwingPointMm : doorway.OtherPointMm;
            double offset = LevelAt(side);
            FloorBuildUp buildUp = work.BuildUp.ForFinish(
                finish.Value.ThicknessMm, offset, SlabStepPlanner.OffsetAt(work.Interpretation.SlabSteps, side));
            if (!buildUp.Fits)
            {
                lines.Add($"{doorway.OpeningId}: the threshold finish {finish.Value.Code} is thicker than the build-up; no threshold.");
                continue;
            }

            planned.Add((doorway, finish.Value.Code, buildUp));
        }

        int existing = CreateNew(work, work.Factory.FromThresholds(planned), results);
        lines.Insert(0,
            $"Doorways: {work.Doorways.Count}, given a threshold: {planned.Count}" +
            (existing > 0 ? $" ({existing} already in the model)" : string.Empty) +
            (bare > 0 ? $", without a finish on either side: {bare}." : "."));
        sections.Add(new ImportReportSection("Thresholds", planned.Count, lines, ImportReportSeverity.Info));
    }
}
