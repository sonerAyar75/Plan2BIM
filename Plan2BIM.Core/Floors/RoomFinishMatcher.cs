using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Gives the rooms of the host model the finishes of the labels standing in them.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>A label belongs to the smallest room containing it; a label in no room is a warning and not used.</description></item>
/// <item><description>A room with labels of different finishes (code or thickness) is an error and gets no finish; labels of the same finish are fine, the first text names the room.</description></item>
/// <item><description>A room that has a drawn finish outline keeps it: its labels are not used (warning). The drawn outline wins, so a room with a special part (a shower tray) is drawn whole.</description></item>
/// <item><description>A room with neither a label nor a drawn finish is a warning (a shaft or a stair may need none).</description></item>
/// </list>
/// Host-independent: the host passes its rooms as outlines (<see cref="RoomOutline"/>).
/// </remarks>
public sealed class RoomFinishMatcher
{
    /// <summary>Distance (mm) within which a point on a room outline counts as inside the room.</summary>
    public double ToleranceMm { get; init; } = 1.0;

    /// <summary>Matches the labels to the rooms.</summary>
    /// <param name="rooms">Rooms of the host model on the level of the import.</param>
    /// <param name="labels">Room labels that passed the checks (<see cref="FloorInterpretation.RoomFinishes"/>).</param>
    /// <param name="drawnFinishes">Finishes drawn as outlines; rooms they lie in keep them.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public RoomFinishMatch Match(
        IReadOnlyList<RoomOutline> rooms,
        IReadOnlyList<RoomFinishPlan> labels,
        IReadOnlyList<FloorFinishModel> drawnFinishes)
    {
        ArgumentNullException.ThrowIfNull(rooms);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(drawnFinishes);

        var issues = new List<FloorIssue>();
        var labelsByRoom = rooms.ToDictionary(r => r, _ => new List<RoomFinishPlan>());
        foreach (RoomFinishPlan plan in labels)
        {
            RoomOutline? room = rooms
                .Where(r => r.Boundary.Contains(plan.Label.PositionMm, ToleranceMm))
                .OrderBy(r => r.Boundary.Area)
                .FirstOrDefault();
            if (room is null)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.LabelOutsideRooms, plan.Label.Handle, plan.Label.PositionMm,
                    $"{Name(plan)} stands in no room and was not used."));
                continue;
            }

            labelsByRoom[room].Add(plan);
        }

        var assignments = new List<RoomFinishAssignment>();
        foreach (RoomOutline room in rooms)
        {
            List<RoomFinishPlan> roomLabels = labelsByRoom[room];
            Vector2 location = roomLabels.Count > 0 ? roomLabels[0].Label.PositionMm : room.Boundary.Outer.Centroid;
            FloorFinishModel? drawn = drawnFinishes.FirstOrDefault(f => Overlaps(room, f));

            if (drawn is not null)
            {
                foreach (RoomFinishPlan plan in roomLabels)
                {
                    issues.Add(FloorIssue.Warning(
                        FloorIssueCode.LabelInDrawnFinish, plan.Label.Handle, plan.Label.PositionMm,
                        $"{Name(plan)} stands in a room with the drawn finish {drawn.Id} ({drawn.SourceLayer}); " +
                        "the drawn outline is used."));
                }

                continue;
            }

            if (roomLabels.Count == 0)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.RoomWithoutFinish, null, location,
                    $"Room {room.Id} has no finish label and no drawn finish, and gets no finish."));
                continue;
            }

            if (roomLabels.Select(p => (p.Label.Code, p.Label.FinishThicknessMm)).Distinct().Count() > 1)
            {
                string finishes = string.Join(", ", roomLabels.Select(p =>
                    $"\"{p.Label.RoomName}\" on {p.Label.SourceLayer} at ({p.Label.PositionMm.X:F0}, {p.Label.PositionMm.Y:F0})"));
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.ConflictingLabels, roomLabels[0].Label.Handle, location,
                    $"Room {room.Id} has labels of different finishes ({finishes}) and gets no finish; keep one, or draw the other part on FLOOR-ZONE."));
                continue;
            }

            string roomName = roomLabels.Select(p => p.Label.RoomName).FirstOrDefault(n => n.Length > 0) ?? string.Empty;
            assignments.Add(new RoomFinishAssignment(room, roomLabels[0], roomName));
        }

        return new RoomFinishMatch(assignments, issues);
    }

    /// <summary>
    /// Whether a drawn finish lies in a room: the centre of either one is inside the other (they
    /// are both bounded by the same wall faces, so their outlines may coincide).
    /// </summary>
    private bool Overlaps(RoomOutline room, FloorFinishModel finish) =>
        room.Boundary.ContainsStrictly(finish.Boundary.Outer.Centroid, ToleranceMm) ||
        finish.Boundary.ContainsStrictly(room.Boundary.Outer.Centroid, ToleranceMm);

    /// <summary>Name of a label for messages.</summary>
    private static string Name(RoomFinishPlan plan) => $"Room label {plan.Label.Id} ({plan.Label.SourceLayer})";
}
