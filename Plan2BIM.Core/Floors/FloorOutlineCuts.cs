namespace Plan2BIM.Core.Floors;

/// <summary>
/// Outline work for the room finishes: what lies inside a room, and the room's outline with those
/// cut out (zones, slab steps, feet of raised floors, sloped areas and ramps).
/// </summary>
internal static class FloorOutlineCuts
{
    /// <summary>
    /// The slab steps lying inside a room, each with the smallest room around it; steps a zone is
    /// drawn over are left to the zone, which gives their finish.
    /// </summary>
    public static List<(RoomOutline Room, SlabStepPlan Step)> StepsInRooms(
        IReadOnlyList<RoomOutline> rooms, IReadOnlyList<SlabStepPlan> steps, IReadOnlyList<FloorFinishPlan> zones)
    {
        var islands = new List<(RoomOutline Room, SlabStepPlan Step)>();
        foreach (SlabStepPlan step in steps)
        {
            FloorLoop outline = step.Step.Boundary.Outer;
            if (zones.Any(z => outline.Points.All(p => z.Finish.Boundary.Outer.Contains(p, 1.0))))
                continue;

            RoomOutline? room = rooms
                .Where(r => r.Boundary.Outer.Encloses(outline, 1.0) && !r.Boundary.Holes.Any(h => h.Encloses(outline, 1.0)))
                .OrderBy(r => r.Boundary.Outer.Area)
                .FirstOrDefault();
            if (room is not null)
                islands.Add((room, step));
        }

        return islands;
    }

    /// <summary>A room's outline with outlines inside it cut out (only the outermost ones): slab steps, feet of raised floors.</summary>
    public static FloorBoundary CutLoops(FloorBoundary room, IEnumerable<FloorLoop> loops)
    {
        List<FloorLoop> outlines = loops.ToList();
        List<FloorLoop> outermost = outlines
            .Where(o => !outlines.Any(other => !ReferenceEquals(other, o) && other.Encloses(o, 1.0)))
            .Where(o => !room.Holes.Any(h => h.Encloses(o, 1.0)))
            .ToList();
        return outermost.Count == 0 ? room : new FloorBoundary(room.Outer, room.Holes.Concat(outermost).ToList());
    }

    /// <summary>The raised floors whose top lies inside a room's outline.</summary>
    public static IEnumerable<RaisedFloorPlan> RaisedIn(FloorLoop roomOuter, IEnumerable<RaisedFloorPlan> raised) =>
        raised.Where(r => roomOuter.Encloses(r.Top.Boundary.Outer, 1.0));

    /// <summary>The zones lying inside a room's outline (any depth).</summary>
    public static IEnumerable<FloorFinishPlan> ZonesIn(FloorLoop roomOuter, IEnumerable<FloorFinishPlan> zones) =>
        zones.Where(z => roomOuter.Encloses(z.Finish.Boundary.Outer, 1.0));

    /// <summary>
    /// A room's outline with its outermost zones cut out (the zones inside those are cut from them),
    /// besides the columns and shafts it already leaves out.
    /// </summary>
    public static FloorBoundary CutZones(FloorBoundary room, IReadOnlyList<FloorFinishPlan> zones)
    {
        List<FloorFinishPlan> inside = ZonesIn(room.Outer, zones)
            .Where(z => !room.Holes.Any(h => h.Encloses(z.Finish.Boundary.Outer, 1.0)))
            .ToList();
        List<FloorLoop> outermost = inside
            .Where(z => !inside.Any(o => !ReferenceEquals(o, z) && o.Finish.Boundary.Outer.Encloses(z.Finish.Boundary.Outer, 1.0)))
            .Select(z => z.Finish.Boundary.Outer)
            .ToList();
        return outermost.Count == 0 ? room : new FloorBoundary(room.Outer, room.Holes.Concat(outermost).ToList());
    }
}
