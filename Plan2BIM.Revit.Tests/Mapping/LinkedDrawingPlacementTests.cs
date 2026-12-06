using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Revit.Links;

namespace Plan2BIM.Revit.Tests.Mapping;

/// <summary>LinkedDrawingPlacement: a link's transform becomes a turn and a move, or a reason to refuse it.</summary>
public sealed class LinkedDrawingPlacementTests
{
    private static readonly (double, double, double) Z = (0, 0, 1);

    [Fact]
    public void TurnedAndMovedLink_GivesThePlacementInMillimetres()
    {
        double a = 30 * Math.PI / 180;
        bool ok = LinkedDrawingPlacement.TryCreate(
            (10, -2, 3), (Math.Cos(a), Math.Sin(a), 0), (-Math.Sin(a), Math.Cos(a), 0), Z,
            out PlanTransform? placement, out string? problem);

        Assert.True(ok);
        Assert.Null(problem);
        Assert.Equal(a, placement!.AngleRadians, 9);
        Assert.Equal(3048, placement.TranslationMm.X, 6);     // 10 ft
        Assert.Equal(-609.6, placement.TranslationMm.Y, 6);   // the height (3 ft) is not used
    }

    [Fact]
    public void LinkAtTheOrigin_IsTheIdentity()
    {
        Assert.True(LinkedDrawingPlacement.TryCreate((0, 0, 0), (1, 0, 0), (0, 1, 0), Z, out PlanTransform? placement, out _));
        Assert.True(placement!.IsIdentity);
    }

    [Fact]
    public void MirroredLink_IsRefused()
    {
        Assert.False(LinkedDrawingPlacement.TryCreate((0, 0, 0), (-1, 0, 0), (0, 1, 0), Z, out PlanTransform? placement, out string? problem));
        Assert.Null(placement);
        Assert.Contains("mirrored", problem);
    }

    [Fact]
    public void ScaledLink_IsRefused()
    {
        Assert.False(LinkedDrawingPlacement.TryCreate((0, 0, 0), (10, 0, 0), (0, 10, 0), (0, 0, 10), out _, out string? problem));
        Assert.Contains("scaled", problem);
    }

    [Fact]
    public void TiltedLink_IsRefused()
    {
        double c = Math.Sqrt(0.5);
        Assert.False(LinkedDrawingPlacement.TryCreate((0, 0, 0), (c, 0, c), (0, 1, 0), (-c, 0, c), out _, out string? problem));
        Assert.Contains("tilted", problem);
    }

    [Fact]
    public void Units_ScaleOne_IsAccepted()
    {
        Assert.Null(LinkedDrawingUnits.Problem(1, 1));
        Assert.Null(LinkedDrawingUnits.Problem(1, null));
        Assert.Null(LinkedDrawingUnits.Problem(null, null));   // what Revit does not give is not checked
        Assert.Equal("Import units: millimeter, scale factor: 1, instance scale: 1.", LinkedDrawingUnits.Describe("millimeter", 1, 1));
    }

    [Fact]
    public void Units_OtherScales_AreRefused()
    {
        Assert.Contains("Scale Factor is 0.1", LinkedDrawingUnits.Problem(0.1, 1));
        Assert.Contains("instance is scaled (2)", LinkedDrawingUnits.Problem(1, 2));
    }

    /// <summary>A drawing in centimetres linked with Import Units Centimeter is the right use: accepted.</summary>
    [Fact]
    public void Units_ImportUnitsOfTheDrawingsUnit_Fit()
    {
        var centimetres = new DrawingUnitResolution(DrawingUnit.Centimetres, DrawingUnitSource.Measured, DrawingUnit.Millimetres, DrawingUnit.Centimetres);

        Assert.Null(LinkedDrawingUnits.Mismatch("Centimeter", centimetres));
        Assert.Null(LinkedDrawingUnits.Mismatch(null, centimetres));            // not given: not checked
        Assert.Null(LinkedDrawingUnits.Mismatch("Auto-Detect", centimetres));   // not a unit: not checked
        Assert.Null(LinkedDrawingUnits.Mismatch("Millimeter", DrawingUnitResolution.AssumedMillimetres));
    }

    /// <summary>A drawing in centimetres linked as millimetres shows ten times smaller: refused, with the fix.</summary>
    [Fact]
    public void Units_OtherImportUnits_AreRefusedWithTheFix()
    {
        var centimetres = new DrawingUnitResolution(DrawingUnit.Centimetres, DrawingUnitSource.Measured, DrawingUnit.Millimetres, DrawingUnit.Centimetres);

        string? problem = LinkedDrawingUnits.Mismatch("Millimeter", centimetres);

        Assert.NotNull(problem);
        Assert.Contains("read in centimetres (from the wall thicknesses)", problem);
        Assert.Contains("10 times smaller", problem);
        Assert.Contains("Set Import Units to Centimeter", problem);
    }

    [Fact]
    public void LinkedDrawing_CanImportOnlyWithAFileAPlacementAndNoProblem()
    {
        var placement = new PlanTransform(0, new Vector2(1000, 0));
        Assert.True(new LinkedDrawing(1, "a.dwg", @"C:\a.dwg", "Level 1", placement, null).CanImport);
        Assert.False(new LinkedDrawing(2, "a.dwg", null, "Level 1", placement, "Imported, not linked").CanImport);
        Assert.False(new LinkedDrawing(3, "a.dwg", @"C:\a.dwg", "Level 1", null, null).CanImport);
        Assert.Equal("moved", new LinkedDrawing(4, "a.dwg", @"C:\a.dwg", null, placement, null).PlacementText);
        Assert.Equal("origin", new LinkedDrawing(5, "a.dwg", @"C:\a.dwg", null, PlanTransform.Identity, null).PlacementText);
    }
}
