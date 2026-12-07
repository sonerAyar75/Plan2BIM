using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Walls;
using Plan2BIM.Tests.Openings;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Tests.Walls;

/// <summary>
/// Curved walls: two concentric arcs (or circles) on a wall layer, their radii the layer's thickness
/// apart, are a wall along the arc between them.
/// </summary>
public sealed class CurvedWallTests
{
    private const double Deg = Math.PI / 180;

    private static PlanArcModel Arc(string layer, double cx, double cy, double r, double fromDeg, double toDeg, string handle = "A") =>
        new(Arc2D.FromAngles(new Vector2(cx, cy), r, fromDeg * Deg, toDeg * Deg), layer, handle);

    [Fact]
    public void Arc2D_AnglesNormalised_FullCircle_OverlapAcrossZero()
    {
        Arc2D a = Arc2D.FromAngles(Vector2.Zero, 100, 350 * Deg, 30 * Deg);
        Assert.Equal((350.0, 40.0), (Math.Round(a.StartAngle / Deg, 6), Math.Round(a.SweepAngle / Deg, 6)));
        Assert.True(Arc2D.FromAngles(Vector2.Zero, 100, 0, 0).IsFullCircle);

        Arc2D overlap = Assert.Single(a.Overlap(Arc2D.FromAngles(Vector2.Zero, 50, 10 * Deg, 90 * Deg)));
        Assert.Equal((10.0, 20.0, 100.0), (Math.Round(overlap.StartAngle / Deg, 6), Math.Round(overlap.SweepAngle / Deg, 6), overlap.Radius));
        Assert.Empty(a.Overlap(Arc2D.FromAngles(Vector2.Zero, 50, 100 * Deg, 200 * Deg)));
    }

    [Theory]
    [InlineData(1.0)]    // a half circle counter-clockwise
    [InlineData(-1.0)]   // clockwise
    public void FromBulge_HalfCircle(double bulge)
    {
        Arc2D arc = PlanGeometryReader.FromBulge(new Vector2(0, 0), new Vector2(200, 0), bulge);

        Assert.Equal((100.0, 0.0, 100.0), (Math.Round(arc.Center.X, 6), Math.Round(arc.Center.Y, 6), Math.Round(arc.Radius, 6)));
        Assert.Equal(180.0, arc.SweepAngle / Deg, 6);
        Assert.Equal(bulge > 0 ? -100.0 : 100.0, Math.Round(arc.Mid.Y, 6));   // counter-clockwise from (0,0) runs below the chord
    }

    [Fact]
    public void Finder_ConcentricArcsTheThicknessApart_AreAWall_AlongTheirOverlap()
    {
        var finder = new CurvedWallFinder(new WallLayerRule());
        IReadOnlyList<CurvedWall> walls = finder.Find(new[]
        {
            Arc("WALL-15", 0, 0, 2000, 0, 90, "OUT"),
            Arc("WALL-15", 0, 0, 1850, 10, 120, "IN"),
            Arc("WALL-15", 5000, 0, 1000, 0, 90, "LONE"),
            Arc("NOTES", 0, 0, 1000, 0, 90, "NOTE")
        }, out IReadOnlyList<string> unpaired);

        CurvedWall wall = Assert.Single(walls);
        Assert.Equal((1925.0, 150.0, "WALL-15"), (wall.CenterArc.Radius, wall.ThicknessMm, wall.LayerName));
        Assert.Equal((10.0, 80.0), (Math.Round(wall.CenterArc.StartAngle / Deg, 6), Math.Round(wall.CenterArc.SweepAngle / Deg, 6)));
        Assert.Contains("LONE", Assert.Single(unpaired));   // the note's arc is on no wall layer
    }

    [Fact]
    public void Finder_RadiiNotTheThicknessApart_NoWall_FullCircles_TwoHalves()
    {
        var finder = new CurvedWallFinder(new WallLayerRule());
        Assert.Empty(finder.Find(new[] { Arc("WALL-20", 0, 0, 2000, 0, 90), Arc("WALL-20", 0, 0, 1850, 0, 90) }, out IReadOnlyList<string> unpaired));
        Assert.Equal(2, unpaired.Count);

        IReadOnlyList<CurvedWall> ring = finder.Find(new[]
        {
            new PlanArcModel(new Arc2D(new Vector2(0, 0), 3000, 0, Arc2D.FullTurn), "WALL-20", "C1"),
            new PlanArcModel(new Arc2D(new Vector2(0, 0), 2800, 0, Arc2D.FullTurn), "WALL-20", "C2")
        }, out _);
        Assert.Equal(2, ring.Count);
        Assert.All(ring, w => Assert.Equal((2900.0, 180.0), (w.CenterArc.Radius, Math.Round(w.CenterArc.SweepAngle / Deg, 6))));
    }

    [Fact]
    public void Reader_ArcsCirclesAndPolylinesOnWallLayers()
    {
        var doc = new DxfDocument();
        var wall = new Layer("WALL-15");
        doc.Entities.Add(new Arc(new Vector3(0, 0, 0), 2000, 0, 90) { Layer = wall });
        doc.Entities.Add(new Circle(new Vector3(5000, 0, 0), 500) { Layer = wall });
        doc.Entities.Add(new Polyline2D(new Polyline2DVertex[] { new Polyline2DVertex(0, 0), new Polyline2DVertex(1000, 0, 1), new Polyline2DVertex(2000, 0) }) { Layer = wall });
        doc.Entities.Add(new Arc(new Vector3(0, 0, 0), 900, 0, 90) { Layer = new Layer("NOTES") });

        (IReadOnlyList<PlanLineModel> lines, IReadOnlyList<PlanArcModel> arcs) = new PlanGeometryReader().ReadCurves(doc, new WallLayerRule().IsWallLayer);

        Assert.Single(lines);    // the polyline's straight segment
        Assert.Equal(3, arcs.Count);   // the arc, the circle and the polyline's arc segment
        Assert.Contains(arcs, a => a.Geometry.IsFullCircle);
    }

    [Fact]
    public void BranchTrimmer_OnlyBesideTheJoinOfAStraightAndACurvedWall()
    {
        var main = new LineSegment2D(new Vector2(0, 0), new Vector2(0, 5000));       // 150 mm, a curved wall goes on at (0, 5000)
        var near = new LineSegment2D(new Vector2(-3000, 4900), new Vector2(0, 4900)); // 200 mm, 100 mm below that end
        var far = new LineSegment2D(new Vector2(-3000, 2000), new Vector2(0, 2000));  // 200 mm, an ordinary T
        double[] thickness = { 150, 200, 200 };

        IReadOnlyList<LineSegment2D> trimmed = CurvedJoinBranchTrimmer.Trim(new[] { main, near, far }, thickness, new[] { new Vector2(0, 5000) });
        IReadOnlyList<LineSegment2D> noArc = CurvedJoinBranchTrimmer.Trim(new[] { main, near, far }, thickness, Array.Empty<Vector2>());

        Assert.Equal(-75, trimmed[1].End.X, 6);
        Assert.Equal((main, far), (trimmed[0], trimmed[2]));
        Assert.Equal(0, noArc[1].End.X, 6);
    }

    [Fact]
    public void Template_QuarterAndBay_CurvedWallsMeetTheStraightWallsAtTheirEnds()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));
        List<WallSolid2D> curved = drawing.Analysis.WallSolids.Where(w => w.IsCurved).ToList();

        Assert.Equal(2, drawing.Analysis.CurvedWallCount);
        Assert.Empty(drawing.Analysis.UnpairedArcs);
        Assert.Equal(new[] { 1925.0, 2375.0 }, curved.Select(w => Math.Round(w.CenterArc!.Radius, 3)).Order());
        Assert.All(curved, w => Assert.Equal(150, w.ThicknessMm));

        // Every end of a curved wall is the end of a straight wall's centre line.
        List<Vector2> straightEnds = drawing.Analysis.WallSolids.Where(w => !w.IsCurved)
            .SelectMany(w => new[] { w.CenterLine.Start, w.CenterLine.End }).ToList();
        Assert.All(curved.SelectMany(w => new[] { w.CenterArc!.Start, w.CenterArc.End }).Where(p => p.X < 19000),
            end => Assert.Contains(straightEnds, s => Vector2.Distance(s, end) < 1));
        Assert.DoesNotContain(drawing.Analysis.OpeningIssues, i => i.Code == Core.Openings.OpeningIssueCode.UnmarkedGap);

        // The 200 mm wall running into the 150 mm wall 100 mm below where the bay starts ends at
        // that wall's face, outside the join of the straight and the curved wall (Revit reported
        // the two straight walls as overlapping).
        LineSegment2D branch = drawing.Analysis.WallSolids
            .Where(w => !w.IsCurved && w.ThicknessMm == 200)
            .Select(w => w.CenterLine)
            .Single(l => Math.Abs(l.Start.Y - 11900) < 1 && Math.Abs(l.End.Y - 11900) < 1 && Math.Max(l.Start.X, l.End.X) > 15000);
        Assert.Equal(15050, Math.Max(branch.Start.X, branch.End.X), 3);

        // Revit must not join it there either: a join would reach back into the other wall.
        WallSolid2D branchSolid = drawing.Analysis.WallSolids.Single(w => !w.IsCurved && w.CenterLine == branch);
        Assert.True(branch.End.X > branch.Start.X ? branchSolid.UnjoinedEnd : branchSolid.UnjoinedStart);
        Assert.Equal(1, drawing.Analysis.WallSolids.Count(w => w.UnjoinedStart || w.UnjoinedEnd));

        var requests = new WallCreationRequestFactory().FromWallSolids(drawing.Analysis.WallSolids);
        WallCreationRequest quarter = requests.Single(r => r.CenterArc is { Radius: > 1924 and < 1926 });
        Assert.Equal(1925 * Math.PI / 2, quarter.LengthMm, 6);
        Assert.NotNull(quarter.ArcMidMm);
    }
}
