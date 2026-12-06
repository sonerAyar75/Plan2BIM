using Plan2BIM.Core.Dxf;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Tests.Openings;
using netDxf;

namespace Plan2BIM.Tests.Dxf;

/// <summary>
/// A drawing linked in Revit may be moved and rotated there. <see cref="DxfDocumentPlacement"/>
/// moves the loaded drawing before the readers see it, so everything they find must be what they
/// find in the unmoved drawing, moved the same way.
/// </summary>
public sealed class DrawingPlacementTests
{
    private const double ToleranceMm = 0.5;

    private static readonly PlanTransform Placement = new(30 * Math.PI / 180, new Vector2(12_345, -6_789));

    private readonly string _dwg = OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dwg");

    [Fact]
    public void PlanTransform_AppliesRotationThenTranslation_AndInverts()
    {
        var t = new PlanTransform(Math.PI / 2, new Vector2(100, 0));

        AssertNear(new Vector2(100, 10), t.Apply(new Vector2(10, 0)));
        AssertNear(new Vector2(10, 0), t.Inverse().Apply(new Vector2(100, 10)));
        Assert.True(PlanTransform.Identity.IsIdentity);
        Assert.True(new PlanTransform(2 * Math.PI, Vector2.Zero).IsIdentity);
        Assert.False(t.IsIdentity);
    }

    [Fact]
    public void PlacedTemplate_WallsColumnsAndOpeningsAreTheUnplacedOnesMoved()
    {
        DxfDrawing plain = new DxfCenterLinePipeline().AnalyzeDrawing(_dwg);
        DxfDrawing placed = new DxfCenterLinePipeline().AnalyzeDrawing(_dwg, Placement);
        DxfCenterLinePipeline.Result a = plain.Analysis, b = placed.Analysis;

        Assert.Equal(a.WallSolids.Count, b.WallSolids.Count);
        Assert.Equal(a.CurvedWallCount, b.CurvedWallCount);
        AssertSameItems(
            a.WallSolids.Select(w => (Key: $"{w.ThicknessMm:F0} {(w.IsCurved ? $"r{w.CenterArc!.Radius:F0}" : "")}", Points: new[] { Placement.Apply(w.CenterLine.Start), Placement.Apply(w.CenterLine.End) })),
            b.WallSolids.Select(w => (Key: $"{w.ThicknessMm:F0} {(w.IsCurved ? $"r{w.CenterArc!.Radius:F0}" : "")}", Points: new[] { w.CenterLine.Start, w.CenterLine.End })),
            unordered: true);

        AssertSameItems(
            a.Columns.Select(c => (Key: $"{c.RadiusMm:F0} {c.Outline.Count}", Points: new[] { Placement.Apply(c.Centroid) })),
            b.Columns.Select(c => (Key: $"{c.RadiusMm:F0} {c.Outline.Count}", Points: new[] { c.Centroid })));

        // Doors and windows keep their block, their place and their handing. Handing is told relative
        // to the wall direction, which may come out reversed after turning (End/Right is then
        // Start/Left), so the hinge side and the swing side are compared as points instead.
        AssertSameItems(
            a.Openings.Select(o => (Key: o.Marker.BlockName, Points: HandingPoints(o).Select(Placement.Apply).ToArray())),
            b.Openings.Select(o => (Key: o.Marker.BlockName, Points: HandingPoints(o))));
        Assert.Equal(a.OpeningIssues.Select(i => i.Code).Order(), b.OpeningIssues.Select(i => i.Code).Order());
        Assert.Equal(a.AmbiguityCount, b.AmbiguityCount);
    }

    [Fact]
    public void PlacedTemplate_FloorsLabelsAndLevelMarksAreTheUnplacedOnesMoved()
    {
        DxfFloorReadResult a = new DxfFloorReader().Read(new DxfCenterLinePipeline().AnalyzeDrawing(_dwg).Document);
        DxfFloorReadResult b = new DxfFloorReader().Read(new DxfCenterLinePipeline().AnalyzeDrawing(_dwg, Placement).Document);

        AssertSameItems(
            a.Slabs.Select(s => (Key: $"{s.Boundary.Area / 1e4:F0} {s.Boundary.Holes.Count}", Points: new[] { Placement.Apply(s.Boundary.Outer.Centroid) })),
            b.Slabs.Select(s => (Key: $"{s.Boundary.Area / 1e4:F0} {s.Boundary.Holes.Count}", Points: new[] { s.Boundary.Outer.Centroid })));
        AssertSameItems(
            a.Finishes.Select(f => (Key: $"{f.Boundary.Area / 1e4:F0} {f.Boundary.Holes.Count}", Points: new[] { Placement.Apply(f.Boundary.Outer.Centroid) })),
            b.Finishes.Select(f => (Key: $"{f.Boundary.Area / 1e4:F0} {f.Boundary.Holes.Count}", Points: new[] { f.Boundary.Outer.Centroid })));
        AssertSameItems(
            a.Labels.Select(l => (Key: $"{l.Code} {l.RoomName}", Points: new[] { Placement.Apply(l.PositionMm) })),
            b.Labels.Select(l => (Key: $"{l.Code} {l.RoomName}", Points: new[] { l.PositionMm })));
        AssertSameItems(
            a.LevelMarks.Select(m => (Key: m.Text, Points: new[] { Placement.Apply(m.PositionMm) })),
            b.LevelMarks.Select(m => (Key: m.Text, Points: new[] { m.PositionMm })));
        Assert.Equal((a.Zones.Count, a.Slopes.Count, a.Ramps.Count, a.RampLines.Count), (b.Zones.Count, b.Slopes.Count, b.Ramps.Count, b.RampLines.Count));
    }

    /// <summary>
    /// Every expected item has an actual item with the same key and the same points within
    /// <see cref="ToleranceMm"/>, one to one; with <paramref name="unordered"/> a two-point item
    /// may also match with its points swapped.
    /// </summary>
    private static void AssertSameItems(
        IEnumerable<(string Key, Vector2[] Points)> expected,
        IEnumerable<(string Key, Vector2[] Points)> actual,
        bool unordered = false)
    {
        List<(string Key, Vector2[] Points)> left = actual.ToList();
        List<(string Key, Vector2[] Points)> wanted = expected.ToList();
        Assert.Equal(wanted.Count, left.Count);
        foreach ((string key, Vector2[] points) in wanted)
        {
            int index = left.FindIndex(x => x.Key == key && (Near(x.Points, points) || (unordered && Near(x.Points, points.Reverse().ToArray()))));
            Assert.True(index >= 0, $"No placed match for {key} at {string.Join(" ", points)}");
            left.RemoveAt(index);
        }
    }

    /// <summary>The opening's centre, a point 1 m towards its hinge and a point 1 m to its swing side (centre when not set).</summary>
    private static Vector2[] HandingPoints(Core.Openings.OpeningModel opening)
    {
        Vector2 center = opening.Placement.CenterOnWallMm;
        Vector2 along = Vector2.Normalize(opening.Placement.WallDirection) * 1000;
        Vector2 left = new(-along.Y, along.X);
        Vector2 hinge = opening.Handing?.HingeEnd switch
        {
            Core.Openings.HingeEnd.End => center + along,
            Core.Openings.HingeEnd.Start => center - along,
            _ => center
        };
        Vector2 swing = opening.Handing is null ? center
            : opening.Handing.SwingSide == Core.Openings.SwingSide.Left ? center + left : center - left;
        return new[] { center, hinge, swing };
    }

    private static bool Near(Vector2[] a, Vector2[] b) =>
        a.Length == b.Length && a.Zip(b).All(p => Vector2.Distance(p.First, p.Second) <= ToleranceMm);

    private static void AssertNear(Vector2 expected, Vector2 actual) =>
        Assert.True(Vector2.Distance(expected, actual) < 1e-9, $"Expected {expected}, got {actual}");
}
