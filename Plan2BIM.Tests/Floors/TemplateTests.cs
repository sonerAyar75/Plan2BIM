using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Walls;
using static Plan2BIM.Tests.Openings.OpeningTestFixtures;

namespace Plan2BIM.Tests.Floors;

/// <summary>
/// The drawing template given to users (<c>Samples/Plan2BIM-Template.dxf</c>): every layer the
/// add-in reads, the blocks with their attributes, and a small flat drawn by the rules, with a
/// bedroom bordered on <c>FLOOR-ZONE</c>, a bathroom with a sloped shower, two marble-clad bases and an
/// entrance ramp.
/// The legend is on NOTES and is not imported.
/// </summary>
public sealed class TemplateTests
{
    private static readonly AnalyzedDrawing Drawing = new CenterLinePipeline().AnalyzeDrawing(TestDataPath("Plan2BIM-Template.dxf"));

    [Fact]
    public void Template_HasTheLayersTheAddInReads()
    {
        string[] layers = Drawing.Plan.Layers.Select(l => l.Name).ToArray();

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
        netDxf.DxfDocument template = netDxf.DxfDocument.Load(TestDataPath("Plan2BIM-Template.dxf"));
        Assert.True(template.Blocks.Contains(block), block);
        Assert.Equal(tags.Order(), template.Blocks[block].AttributeDefinitions.Values.Select(a => a.Tag).Order());
    }

    [Fact]
    public void Template_ReadsAsAFlat_TheLegendIsNotImported()
    {
        CenterLinePipeline.Result analysis = Drawing.Analysis;
        Assert.NotEmpty(analysis.WallSolids);
        Assert.Equal(4, analysis.Columns.Count);
        Assert.Equal(analysis.OpeningMarkerCount, analysis.Openings.Count);   // every block in a wall
        Assert.DoesNotContain(analysis.OpeningIssues, i => i.Severity == Core.Openings.OpeningIssueSeverity.Error);

        FloorReadResult floors = new FloorReader().Read(Drawing.Plan);
        Assert.Equal(new[] { "FLOOR-STRUCTURAL-15", "FLOOR-STRUCTURAL-15", "FLOOR-STRUCTURAL-20", "FLOOR-STRUCTURAL-20" }, floors.Slabs.Select(s => s.SourceLayer).Order());   // the floor, the ramp's slab and the bodies of the two bases
        Assert.Equal(2, floors.Zones.Count);
        Assert.DoesNotContain(floors.Labels, l => l.SourceLayer == "NOTES");
        Assert.DoesNotContain(floors.Issues, i => i.Severity == FloorIssueSeverity.Error);
    }

    [Fact]
    public void Template_TwoMarbleCladBases_ConcreteBodiesStandOnTheFloorSlab()
    {
        FloorReadResult floors = new FloorReader().Read(Drawing.Plan);
        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(floors);

        Dictionary<string, RaisedFloorPlan> bases = result.RaisedFloors.ToDictionary(r => r.Name);
        Assert.Equal(new[] { "Sculpture Base", "Test Base" }, bases.Keys.Order());
        foreach (RaisedFloorPlan raised in bases.Values)
        {
            Assert.Equal(("MARBLE", 30.0, "MARBLE", 20.0, 200.0),
                (raised.Top.Code, raised.Top.FinishThicknessMm, raised.Side!.Code, raised.Side.FinishThicknessMm, raised.LevelOffsetMm));
            Assert.Equal(("FLOOR-STRUCTURAL-20", 200.0), (raised.Step!.Step.SourceLayer, raised.Step.Step.TopOffsetMm));
        }

        Assert.Equal(20, bases["Sculpture Base"].OverhangMm, 6);   // the top reaches 2 cm beyond the sides
        Assert.Equal(0, bases["Test Base"].OverhangMm, 6);         // top and sides drawn on top of each other
        Assert.Empty(Assert.Single(result.Slabs, s => s.Id == "S001").Boundary.Holes);   // 20 cm bodies stand on the slab
        Assert.DoesNotContain(result.Issues, i => i.Severity == FloorIssueSeverity.Error || i.Code == FloorIssueCode.SlabStepDeeperThanSlab);
    }
}
