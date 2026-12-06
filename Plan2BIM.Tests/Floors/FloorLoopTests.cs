using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Tests.Floors;

/// <summary>Floor loops: area, arcs and containment.</summary>
public sealed class FloorLoopTests
{
    private static FloorLoop Square(double x, double y, double size) => new(new[]
    {
        new Vector2(x, y), new Vector2(x + size, y), new Vector2(x + size, y + size), new Vector2(x, y + size)
    });

    [Fact]
    public void Square_AreaAndCentroid()
    {
        FloorLoop loop = Square(0, 0, 1000);

        Assert.Equal(1_000_000, loop.Area, 3);
        Assert.Equal(500, loop.Centroid.X, 6);
        Assert.Equal(500, loop.Centroid.Y, 6);
        Assert.False(loop.HasArcs);
    }

    [Fact]
    public void Circle_KeepsArcs_AreaCloseToCircle()
    {
        FloorLoop loop = FloorLoop.FromCircle(new Vector2(0, 0), 1000);

        Assert.True(loop.HasArcs);
        Assert.Equal(2, loop.Vertices.Count);
        Assert.Equal(Math.PI * 1_000_000, loop.Area, tolerance: 0.01 * Math.PI * 1_000_000);
        Assert.True(loop.Contains(new Vector2(0, 990)));
        Assert.False(loop.Contains(new Vector2(800, 800)));
    }

    [Fact]
    public void ArcSegment_BulgesOutward()
    {
        // A 2000 × 1000 rectangle whose top edge (right to left, counter-clockwise) is a half circle.
        var loop = new FloorLoop(
            new[] { new Vector2(0, 0), new Vector2(2000, 0), new Vector2(2000, 1000), new Vector2(0, 1000) },
            new[] { 0.0, 0.0, 1.0, 0.0 });

        Assert.True(loop.Contains(new Vector2(1000, 1900)));
        Assert.Equal(2_000_000 + Math.PI * 1_000_000 / 2, loop.Area, tolerance: 20_000);
    }

    [Fact]
    public void Encloses_InnerSquare_True_OverlappingSquare_False()
    {
        FloorLoop outer = Square(0, 0, 1000);

        Assert.True(outer.Encloses(Square(100, 100, 200)));
        Assert.False(outer.Encloses(Square(900, 900, 200)));
        Assert.False(Square(100, 100, 200).Encloses(outer));
    }

    [Fact]
    public void Constructor_NoArea_Throws()
    {
        Assert.Throws<ArgumentException>(() => new FloorLoop(new[]
        {
            new Vector2(0, 0), new Vector2(100, 0), new Vector2(200, 0)
        }));
    }

    [Fact]
    public void Boundary_PointInHole_IsNotOnFloor()
    {
        var boundary = new FloorBoundary(Square(0, 0, 1000), new[] { Square(400, 400, 200) });

        Assert.Equal(1_000_000 - 40_000, boundary.Area, 3);
        Assert.True(boundary.Contains(new Vector2(100, 100)));
        Assert.False(boundary.Contains(new Vector2(500, 500)));
        Assert.True(boundary.Contains(new Vector2(400, 500)));
    }

    [Fact]
    public void IsSelfIntersecting_SimpleShapes_False()
    {
        Assert.False(Square(0, 0, 1000).IsSelfIntersecting());
        Assert.False(FloorLoop.FromCircle(new Vector2(0, 0), 500).IsSelfIntersecting());
        Assert.False(new FloorLoop(
            new[] { new Vector2(0, 0), new Vector2(2000, 0), new Vector2(2000, 1000), new Vector2(0, 1000) },
            new[] { 0.0, 0.0, 1.0, 0.0 }).IsSelfIntersecting());
        Assert.False(new FloorLoop(new[]
        {
            new Vector2(0, 0), new Vector2(400, 0), new Vector2(400, 100),
            new Vector2(100, 100), new Vector2(100, 400), new Vector2(0, 400)
        }).IsSelfIntersecting());
    }

    [Fact]
    public void IsSelfIntersecting_FigureEight_True()
    {
        // Lopsided, so its parts do not cancel and it forms a loop.
        var loop = new FloorLoop(new[]
        {
            new Vector2(0, 0), new Vector2(3000, 1000), new Vector2(3000, 0), new Vector2(0, 2000)
        });

        Assert.True(loop.IsSelfIntersecting());
        Assert.True(FloorLoop.IsSelfIntersecting(new[]
        {
            new Vector2(0, 0), new Vector2(1000, 1000), new Vector2(1000, 0), new Vector2(0, 1000)
        }));
    }

    [Fact]
    public void DistanceTo_SeparateTouchingAndCrossing()
    {
        FloorLoop a = Square(0, 0, 1000);

        Assert.Equal(500, a.DistanceTo(Square(1500, 0, 1000)), 6);
        Assert.Equal(0, a.DistanceTo(Square(1000, 200, 500)), 6);
        Assert.Equal(0, a.DistanceTo(Square(500, 500, 1000)), 6);
        Assert.Equal(200, a.DistanceTo(Square(200, 200, 600)), 6);
    }
}
