using Plan2BIM.Core.Drawings;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Openings;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Tests.Pipeline;

/// <summary>Layers switched off or frozen are not read; the default door and window types of the type map.</summary>
public sealed class HiddenLayersTests
{
    [Fact]
    public void Read_EntitiesOnOffOrFrozenLayers_AreLeftOut()
    {
        var doc = new DxfDocument();
        doc.Layers.Add(new Layer("WALL-20"));
        doc.Layers.Add(new Layer("FURNITURE") { IsVisible = false });
        doc.Layers.Add(new Layer("HATCH") { IsFrozen = true });
        doc.Entities.Add(new Line(new netDxf.Vector2(0, 0), new netDxf.Vector2(1000, 0)) { Layer = doc.Layers["WALL-20"] });
        doc.Entities.Add(new Line(new netDxf.Vector2(0, 0), new netDxf.Vector2(1000, 0)) { Layer = doc.Layers["FURNITURE"] });
        doc.Entities.Add(new Circle(new netDxf.Vector2(0, 0), 100) { Layer = doc.Layers["HATCH"] });

        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM-hidden-{Guid.NewGuid():N}.dxf");
        doc.Save(path);
        try
        {
            PlanDrawing read = DrawingReader.Default.Read(path);
            PlanDrawing all = new DrawingReader(DrawingReader.Default.Sources) { SkipHiddenLayers = false }.Read(path);

            Assert.Equal("WALL-20", Assert.Single(read.Entities).Layer);
            Assert.Equal(3, all.Entities.Count);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TypeMap_WithDefault_ReplacesOrRemovesTheStarRow()
    {
        var map = new OpeningTypeMap(new[]
        {
            new OpeningTypeMapEntry(OpeningCategory.Door, "1", "Single::900"),
            new OpeningTypeMapEntry(OpeningCategory.Door, "*", "Single::800"),
            new OpeningTypeMapEntry(OpeningCategory.Window, "*", "Fixed::600")
        });

        OpeningTypeMap changed = map.WithDefault(OpeningCategory.Door, "Double::1600").WithDefault(OpeningCategory.Window, null);

        Assert.Equal("Single::800", map.DefaultOf(OpeningCategory.Door));
        Assert.Equal("Double::1600", changed.DefaultOf(OpeningCategory.Door));
        Assert.Equal("Double::1600", changed.Resolve(OpeningCategory.Door, "7"));
        Assert.Equal("Single::900", changed.Resolve(OpeningCategory.Door, "1"));
        Assert.Null(changed.DefaultOf(OpeningCategory.Window));
        Assert.Single(changed.Entries, e => e.Code == "*");
    }
}
