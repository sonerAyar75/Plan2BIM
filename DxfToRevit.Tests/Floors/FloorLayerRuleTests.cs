using DxfToRevit.Core.Floors;

namespace DxfToRevit.Tests.Floors;

/// <summary>
/// Floor layer names: <c>FLOOR-STRUCTURAL-&lt;cm&gt;</c> slabs and <c>FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;</c> finishes.
/// </summary>
public sealed class FloorLayerRuleTests
{
    [Theory]
    [InlineData("FLOOR-STRUCTURAL-15", 150)]
    [InlineData("floor-structural-20", 200)]
    [InlineData("  FLOOR-STRUCTURAL-12.5 ", 125)]
    [InlineData("FLOOR-STRUCTURAL-12,5", 125)]
    public void TryParse_SlabLayer_ReadsThickness(string layer, double expectedMm)
    {
        Assert.True(new FloorLayerRule().TryParse(layer, out FloorLayerName? name));
        Assert.Equal(FloorLayerKind.Slab, name!.Kind);
        Assert.Null(name.Code);
        Assert.Equal(expectedMm, name.ThicknessMm, 6);
    }

    [Theory]
    [InlineData("FLOOR-FINISH-CARPET-2", "CARPET", 20)]
    [InlineData("floor-finish-parquet-1.5", "PARQUET", 15)]
    [InlineData("FLOOR-FINISH-CERAMIC-ANTISLIP-1", "CERAMIC-ANTISLIP", 10)]
    [InlineData("FLOOR-FINISH-M1-3", "M1", 30)]
    public void TryParse_FinishLayer_ReadsCodeAndThickness(string layer, string code, double expectedMm)
    {
        Assert.True(new FloorLayerRule().TryParse(layer, out FloorLayerName? name));
        Assert.Equal(FloorLayerKind.Finish, name!.Kind);
        Assert.Equal(code, name.Code);
        Assert.Equal(expectedMm, name.ThicknessMm, 6);
    }

    [Theory]
    [InlineData("FLOOR")]
    [InlineData("FLOOR-15")]
    [InlineData("FLOOR-STRUCTURAL")]
    [InlineData("FLOOR-STRUCTURAL-0")]
    [InlineData("FLOOR-FINISH-2")]
    [InlineData("FLOOR-FINISH-CARPET")]
    [InlineData("FLOOR-SCREED-5")]
    public void TryParse_UnreadableFloorLayer_IsFloorLayerButNotParsed(string layer)
    {
        var rule = new FloorLayerRule();

        Assert.True(rule.IsFloorLayer(layer));
        Assert.False(rule.TryParse(layer, out FloorLayerName? name));
        Assert.Null(name);
    }

    [Theory]
    [InlineData("WALL-20")]
    [InlineData("FLOORING")]
    [InlineData("")]
    [InlineData(null)]
    public void IsFloorLayer_OtherLayer_False(string? layer)
    {
        Assert.False(new FloorLayerRule().IsFloorLayer(layer));
    }

    [Fact]
    public void CustomNames_AreUsed()
    {
        var rule = new FloorLayerRule(new[] { "A-FLOR" }, "STR", "FIN");

        Assert.True(rule.TryParse("A-FLOR-STR-18", out FloorLayerName? slab));
        Assert.Equal(180, slab!.ThicknessMm);
        Assert.True(rule.TryParse("A-FLOR-FIN-TILE-1", out FloorLayerName? finish));
        Assert.Equal("TILE", finish!.Code);
        Assert.False(rule.TryParse("FLOOR-STRUCTURAL-15", out _));
    }

    [Fact]
    public void Constructor_SameKeywords_Throws()
    {
        Assert.Throws<ArgumentException>(() => new FloorLayerRule(null, "X", "x"));
    }
}
