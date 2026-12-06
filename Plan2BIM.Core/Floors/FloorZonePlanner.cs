using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// Turns the zone outlines (<c>FLOOR-ZONE</c>) and the labels standing in them into finishes: a
/// room with a dark marble finish, a light marble border and parquet inside is drawn as two zone
/// outlines, a label on the room's finish layer outside them and one label in each zone.
/// </summary>
/// <remarks>
/// <list type="bullet">
/// <item><description>Zone outlines lie inside one another or apart; two outlines that cross (or coincide) are an error and both are left out.</description></item>
/// <item><description>A label belongs to the smallest zone containing it; labels in no zone are room labels.</description></item>
/// <item><description>A zone is its outline less the labelled zones directly inside it, and takes the finish of its labels; the first text names it.</description></item>
/// <item><description>A zone without a label is a warning and keeps the finish around it; one with labels of different finishes is an error and does too.</description></item>
/// </list>
/// The zones become finishes (<see cref="FloorFinishModel.ZoneName"/> set, ids <c>Z001</c>, ...) and
/// are checked like drawn finishes; the room around them is cut where they lie (<see cref="FloorImportModule"/>).
/// </remarks>
public static class FloorZonePlanner
{
    /// <summary>The zones with a finish, and the labels that stand in no zone.</summary>
    /// <param name="outlines">Zone outlines read from the drawing.</param>
    /// <param name="labels">Texts on finish layers.</param>
    /// <param name="issues">Issues to add to.</param>
    /// <param name="toleranceMm">Distance within which outlines count as touching.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static (IReadOnlyList<FloorFinishModel> Zones, IReadOnlyList<RoomFinishLabel> RoomLabels) Plan(
        IReadOnlyList<FloorZoneOutline> outlines,
        IReadOnlyList<RoomFinishLabel> labels,
        ICollection<FloorIssue> issues,
        double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(outlines);
        ArgumentNullException.ThrowIfNull(labels);
        ArgumentNullException.ThrowIfNull(issues);
        if (outlines.Count == 0)
            return (Array.Empty<FloorFinishModel>(), labels);

        // Outlines that cross or coincide cannot be nested: both are left out.
        var crossing = new HashSet<int>();
        for (int i = 0; i < outlines.Count; i++)
        {
            for (int j = i + 1; j < outlines.Count; j++)
            {
                FloorLoop a = outlines[i].Loop, b = outlines[j].Loop;
                bool aInB = b.Encloses(a, toleranceMm), bInA = a.Encloses(b, toleranceMm);
                bool cross = aInB && bInA ||
                             !aInB && !bInA && FloorInterpreter.Overlap(new FloorBoundary(a), new FloorBoundary(b), toleranceMm);
                if (cross)
                {
                    crossing.Add(i);
                    crossing.Add(j);
                }
            }
        }

        foreach (int i in crossing.Order())
        {
            issues.Add(FloorIssue.Error(
                FloorIssueCode.ZoneOutlinesCross, outlines[i].Handle, outlines[i].Loop.Centroid,
                $"Zone outline on {outlines[i].SourceLayer} crosses or covers another zone outline; " +
                "zones must lie inside one another or apart. Both were left out."));
        }

        List<int> valid = Enumerable.Range(0, outlines.Count).Where(i => !crossing.Contains(i)).ToList();

        // Each zone's parent is the smallest zone enclosing it.
        var parent = new Dictionary<int, int?>();
        List<int> bySize = valid.OrderByDescending(i => outlines[i].Loop.Area).ToList();
        for (int k = 0; k < bySize.Count; k++)
        {
            int current = bySize[k];
            parent[current] = null;
            for (int m = k - 1; m >= 0; m--)
            {
                if (outlines[bySize[m]].Loop.Encloses(outlines[current].Loop, toleranceMm))
                {
                    parent[current] = bySize[m];
                    break;
                }
            }
        }

        // A label belongs to the smallest zone containing it.
        var labelsOf = valid.ToDictionary(i => i, _ => new List<RoomFinishLabel>());
        var roomLabels = new List<RoomFinishLabel>();
        foreach (RoomFinishLabel label in labels)
        {
            int? zone = valid
                .Where(i => outlines[i].Loop.Contains(label.PositionMm, toleranceMm))
                .OrderBy(i => outlines[i].Loop.Area)
                .Select(i => (int?)i)
                .FirstOrDefault();
            if (zone is null)
            {
                // A label in left-out (crossing) zones would clash with the room's own label.
                if (!crossing.Any(i => outlines[i].Loop.Contains(label.PositionMm, toleranceMm)))
                    roomLabels.Add(label);
            }
            else
                labelsOf[zone.Value].Add(label);
        }

        var labelled = new Dictionary<int, (RoomFinishLabel Label, string Name)>();
        foreach (int i in valid)
        {
            List<RoomFinishLabel> own = labelsOf[i];
            Vector2 location = own.Count > 0 ? own[0].PositionMm : outlines[i].Loop.Centroid;
            if (own.Count == 0)
            {
                issues.Add(FloorIssue.Warning(
                    FloorIssueCode.ZoneWithoutLabel, outlines[i].Handle, location,
                    $"Zone outline on {outlines[i].SourceLayer} has no label on a finish layer; it keeps the finish around it."));
                continue;
            }

            if (own.Select(l => (l.Code.ToUpperInvariant(), l.FinishThicknessMm)).Distinct().Count() > 1)
            {
                issues.Add(FloorIssue.Error(
                    FloorIssueCode.ConflictingZoneLabels, outlines[i].Handle, location,
                    $"Zone outline on {outlines[i].SourceLayer} has labels of different finishes " +
                    $"({string.Join(", ", own.Select(l => l.SourceLayer).Distinct(StringComparer.OrdinalIgnoreCase))}); " +
                    "it keeps the finish around it."));
                continue;
            }

            labelled[i] = (own[0], own.Select(l => l.RoomName).FirstOrDefault(n => n.Length > 0) ?? string.Empty);
        }

        // A zone is cut where the labelled zones directly inside it lie (unlabelled ones in between are skipped).
        int? LabelledParent(int i)
        {
            for (int? p = parent[i]; p is not null; p = parent[p.Value])
            {
                if (labelled.ContainsKey(p.Value))
                    return p;
            }

            return null;
        }

        var holesOf = labelled.Keys.ToDictionary(i => i, _ => new List<FloorLoop>());
        foreach (int i in labelled.Keys)
        {
            if (LabelledParent(i) is int p)
                holesOf[p].Add(outlines[i].Loop);
        }

        var zones = new List<FloorFinishModel>();
        foreach (int i in labelled.Keys.Order())
        {
            (RoomFinishLabel label, string name) = labelled[i];
            ReportTouchingHoles(outlines[i], holesOf[i], issues, toleranceMm);
            zones.Add(new FloorFinishModel(
                $"Z{zones.Count + 1:D3}", label.SourceLayer, outlines[i].Handle,
                new FloorBoundary(outlines[i].Loop, holesOf[i]), label.Code, label.FinishThicknessMm)
            {
                ZoneName = name
            });
        }

        return (zones, roomLabels);
    }

    /// <summary>Warns about zones inside a zone that touch its outline or each other: Revit may refuse the floor.</summary>
    private static void ReportTouchingHoles(FloorZoneOutline zone, List<FloorLoop> holes, ICollection<FloorIssue> issues, double toleranceMm)
    {
        for (int i = 0; i < holes.Count; i++)
        {
            bool touches = holes[i].DistanceTo(zone.Loop) <= toleranceMm ||
                           holes.Where((_, j) => j != i).Any(other => holes[i].DistanceTo(other) <= toleranceMm);
            if (!touches)
                continue;

            issues.Add(FloorIssue.Warning(
                FloorIssueCode.HoleTouchesOutline, zone.Handle, holes[i].Centroid,
                $"A zone inside the zone outline on {zone.SourceLayer} touches its outline or another zone; " +
                "Revit may refuse the floor. Keep them apart, even by a millimetre."));
        }
    }
}
