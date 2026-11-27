using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Floors;
using DxfToRevit.Core.Openings;
using DxfToRevit.Core.Walls;
using static DxfToRevit.Tests.Openings.OpeningTestFixtures;

namespace DxfToRevit.Tests.Floors;

/// <summary>
/// The drawing template given to users: every layer the add-in reads and the blocks with their
/// attributes, and nothing that would be imported (the legend is on NOTES).
/// </summary>
public sealed class TemplateTests
{
    private static readonly DxfDrawing Drawing = new DxfCenterLinePipeline().AnalyzeDrawing(TestDataPath("DxfToRevit-Template.dxf"));

    [Fact]
    public void Template_HasTheLayersTheAddInReads()
    {
        string[] layers = Drawing.Document.Layers.Select(l => l.Name).ToArray();

        foreach (string name in new[] { "COLUMN", "OPENINGS", "ROOM-SEPARATION", "FLOOR-LEVEL", "NOTES" })
            Assert.Contains(name, layers);
        Assert.Contains(layers, l => new WallLayerRule().TryGetThicknessMm(l, out double t) && t == 200);
        Assert.Contains(layers, l => l.StartsWith("FLOOR-STRUCTURAL-", StringComparison.Ordinal));
        Assert.True(layers.Count(l => l.StartsWith("FLOOR-FINISH-", StringComparison.Ordinal)) >= 5);
        Assert.All(Drawing.Document.Layers.Where(l => l.Name != "0" && l.Name != "Defpoints"),
            l => Assert.False(string.IsNullOrWhiteSpace(l.Description), l.Name));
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
    public void Template_ImportsNothing()
    {
        Assert.Empty(Drawing.Analysis.WallSolids);
        Assert.Empty(Drawing.Analysis.Columns);
        Assert.Equal(0, Drawing.Analysis.OpeningMarkerCount);
        Assert.Empty(Drawing.Analysis.OpeningIssues);

        DxfFloorReadResult floors = new DxfFloorReader().Read(Drawing.Document);
        Assert.Empty(floors.Slabs);
        Assert.Empty(floors.Finishes);
        Assert.Empty(floors.LevelMarks);
        Assert.Empty(floors.Issues);
    }
}
