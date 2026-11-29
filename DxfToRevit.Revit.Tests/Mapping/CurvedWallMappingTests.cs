using DxfToRevit.Core.Geometry;
using DxfToRevit.Core.Walls;
using DxfToRevit.Revit.Common;
using DxfToRevit.Revit.Walls;
using netDxf;

namespace DxfToRevit.Revit.Tests.Mapping;

/// <summary>A curved wall request maps to arguments with the point half way along its arc, in feet.</summary>
public sealed class CurvedWallMappingTests
{
    [Fact]
    public void Map_CurvedWall_CarriesItsArcMidpoint_StraightWallNone()
    {
        Arc2D arc = Arc2D.FromAngles(new Vector2(0, 0), 2000, 0, Math.PI / 2);
        var curved = new WallCreationRequest("W1", arc.Start, arc.End, 150) { ArcMidMm = arc.Mid, CenterArc = arc };
        var mapper = new WallCreateArgsMapper();

        WallCreateArgs args = mapper.Map(curved);

        Assert.NotNull(args.ArcMidFeet);
        Assert.Equal(LengthUnitConverter.MmToFeet(arc.Mid.X), args.ArcMidFeet!.Value.X, 9);
        Assert.Equal(LengthUnitConverter.MmToFeet(arc.Mid.Y), args.ArcMidFeet!.Value.Y, 9);
        Assert.Equal(LengthUnitConverter.MmToFeet(1000 * Math.PI), args.LengthFeet, 9);   // along the arc

        Assert.Null(mapper.Map(new WallCreationRequest("W2", new Vector2(0, 0), new Vector2(1000, 0), 150)).ArcMidFeet);
    }
}
