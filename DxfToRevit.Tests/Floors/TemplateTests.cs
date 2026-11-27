using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Floors;
using DxfToRevit.Core.Walls;
using static DxfToRevit.Tests.Openings.OpeningTestFixtures;

namespace DxfToRevit.Tests.Floors;

/// <summary>
/// The drawing template given to users (<c>Samples/DxfToRevit-Template.dxf</c>): every layer the
/// add-in reads, the blocks with their attributes, and a small flat drawn by the rules, with a
/// bedroom bordered on <c>FLOOR-ZONE</c>. The legend is on NOTES and is not imported.
/// </summary>
public sealed class TemplateTests
{
    private static readonly DxfDrawing Drawing = new DxfCenterLinePipeline().AnalyzeDrawing(TestDataPath("DxfToRevit-Template.dxf"));

    [Fact]
    public void Template_HasTheLayersTheAddInReads()
    {
        string[] layers = Drawing.Document.Layers.Select(l => l.Name).ToArray();

        foreach (string name in new[] { "COLUMN", "OPENINGS", "ROOM-SEPARATION", "FLOOR-LEVEL", "FLOOR-ZONE", "NOTES" })
            Assert.Contains(name, layers);
        Assert.Contains(layers, l => new WallLayerRule().TryGetThicknessMm(l, out double t) && t == 200);
        Assert.Contains(layers, l => l.StartsWith("FLOOR-STRUCTURAL-", StringComparison.Ordinal));
        Assert.True(layers.Count(l => l.StartsWith("FLOOR-FINISH-", StringComparison.Ordinal)) >= 5);
    }

    [Theory]
    [InlineData("door", new[] { "TYPE", "HEIGHT" })]
    [InlineData("window", new[] { "TYPE", "HEIGHT", "SILL_HEIGHT" })]
    [InlineData("opening", new[] { "TYPE", "HEIGHT", "SILL_HEIGHT" })]
    [InlineData("level", new[] { "LEVEL" })]
    public void Template_HasTheBlocksWithTheirAttributes(string block, string[] tags)
    {
        Assert.True(Drawing.Document.Blocks.Contains(block), block);
        Assert.Equal(tags.Order(), Drawing.Document.Blocks[block].AttributeDefinitions.Values.Select(a => a.Tag).Order());
    }

    [Fact]
    public void Template_ReadsAsAFlat_TheLegendIsNotImported()
    {
        DxfCenterLinePipeline.Result analysis = Drawing.Analysis;
        Assert.NotEmpty(analysis.WallSolids);
        Assert.Equal(4, analysis.Columns.Count);
        Assert.Equal(analysis.OpeningMarkerCount, analysis.Openings.Count);   // every block in a wall
        Assert.DoesNotContain(analysis.OpeningIssues, i => i.Severity == Core.Openings.OpeningIssueSeverity.Error);

        DxfFloorReadResult floors = new DxfFloorReader().Read(Drawing.Document);
        Assert.Single(floors.Slabs);
        Assert.Equal(2, floors.Zones.Count);
        Assert.DoesNotContain(floors.Labels, l => l.SourceLayer == "NOTES");
        Assert.DoesNotContain(floors.Issues, i => i.Severity == FloorIssueSeverity.Error);
    }
}
