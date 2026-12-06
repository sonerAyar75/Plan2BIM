using Plan2BIM.Core.Floors;
using Plan2BIM.Revit.Common;
using Plan2BIM.Revit.Floors;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Revit.Tests.Mapping;

/// <summary>FloorCreationRequest (mm) → FloorCreateArgs (feet), arcs from bulges, and the floor type names.</summary>
public sealed class FloorMappingTests
{
    private static FloorLoop Rectangle(double x, double y, double w, double h) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    });

    [Fact]
    public void Map_SlabWithHole_FeetOffsetAndEdges()
    {
        var request = new FloorCreationRequest(
            "S001", FloorLayerKind.Slab,
            new FloorBoundary(Rectangle(0, 0, 3048, 3048), new[] { Rectangle(304.8, 304.8, 304.8, 304.8) }),
            FloorTypeProperties.Slab(null, 150), "Level 1", -70) { Comment = "103 Bedroom" };

        FloorCreateArgs args = new FloorCreateArgsMapper().Map(request);

        Assert.True(args.IsStructural);
        Assert.Equal("Level 1", args.LevelName);
        Assert.Equal(LengthUnitConverter.MmToFeet(-70), args.TopOffsetFeet, 9);
        Assert.Equal(4, args.Outer.Count);
        Assert.Equal(10, args.Outer[1].StartXFeet, 9);
        Assert.Equal(0, args.Outer[3].EndYFeet, 9);
        Assert.All(args.Outer, e => Assert.False(e.IsArc));
        Assert.Equal(1, Assert.Single(args.Holes)[0].StartXFeet, 9);
        Assert.Equal("Slab 150 mm", args.LayerName);
        Assert.Equal("103 Bedroom", args.Comment);
    }

    [Fact]
    public void Edges_Circle_TwoArcsThroughTopAndBottom()
    {
        IReadOnlyList<FloorCurveArgs> edges = FloorCreateArgsMapper.Edges(FloorLoop.FromCircle(new Vector2(0, 0), 304.8));

        Assert.Equal(2, edges.Count);
        Assert.All(edges, e => Assert.True(e.IsArc));
        Assert.Equal(0, edges[0].MidXFeet!.Value, 9);
        Assert.Equal(1, edges[0].MidYFeet!.Value, 9);
        Assert.Equal(-1, edges[1].MidYFeet!.Value, 9);
    }

    [Fact]
    public void ArcMiddle_NegativeBulge_OtherSideOfChord()
    {
        Vector2 ccw = FloorCreateArgsMapper.ArcMiddle(new Vector2(0, 0), new Vector2(2000, 0), 1);
        Vector2 cw = FloorCreateArgsMapper.ArcMiddle(new Vector2(0, 0), new Vector2(2000, 0), -0.5);

        Assert.Equal(1000, ccw.X, 9);
        Assert.Equal(-1000, ccw.Y, 9);
        Assert.Equal(500, cw.Y, 9);
    }

    [Fact]
    public void TypeNames_LayersAndTemplate()
    {
        FloorTypeProperties carpet = FloorTypeProperties.Finish(null, "CARPET", new FloorBuildUpCalculator(70).ForFinish(20));
        FloorTypeProperties stone = FloorTypeProperties.Finish(null, "STONE", new FloorBuildUpCalculator(70).ForFinish(70));

        Assert.Equal("Slab 125 mm", FloorTypeNaming.LayerName(FloorTypeProperties.Slab(null, 125)));
        Assert.Equal("CARPET 20 mm + screed 50 mm", FloorTypeNaming.LayerName(carpet));
        Assert.Equal("STONE 70 mm", FloorTypeNaming.LayerName(stone));
        Assert.Equal("Threshold CARPET 20 mm + screed 50 mm", FloorTypeNaming.LayerName(
            FloorTypeProperties.Threshold(null, "CARPET", new FloorBuildUpCalculator(70).ForFinish(20))));
        Assert.Equal("Slab 150 mm (Generic 300mm)", FloorTypeNaming.Name("Slab 150 mm", "Generic 300mm"));
        Assert.Equal("Slab 150 mm (A-B)", FloorTypeNaming.Name("Slab 150 mm", "A:B"));
    }
}
