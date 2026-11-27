using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Floors;
using DxfToRevit.Core.Openings;
using static DxfToRevit.Tests.Openings.OpeningTestFixtures;

namespace DxfToRevit.Tests.Floors;

/// <summary>
/// <c>Samples/SampleRooms.dxf</c> (made by <c>scripts/SampleGenerator</c>): a flat with every kind of
/// element and layer, which must read without a single issue.
/// </summary>
public sealed class SampleRoomsTests
{
    [Fact]
    public void SampleRooms_ReadsEveryElementWithoutIssues()
    {
        DxfDrawing drawing = new DxfCenterLinePipeline().AnalyzeDrawing(TestDataPath("SampleRooms.dxf"));
        DxfCenterLinePipeline.Result analysis = drawing.Analysis;

        Assert.Equal(6, analysis.WallSolids.Count);
        Assert.Equal(2, analysis.ColumnCount);
        Assert.Equal(0, analysis.AmbiguityCount);
        Assert.Equal(new[] { "D100", "D80", "D90", "V40", "W120", "W150", "W150", "W60" },
            analysis.Openings.Select(o => o.Attributes.TypeCode).OrderBy(c => c, StringComparer.Ordinal));
        Assert.Equal(3, analysis.Openings.Count(o => o.Definition.Category == OpeningCategory.Door));
        Assert.Empty(analysis.OpeningIssues);

        DxfFloorReadResult read = new DxfFloorReader().Read(drawing.Document);
        FloorInterpretation floors = new FloorInterpreter(new FloorBuildUpCalculator(70))
            .Interpret(read, analysis.WallSolids.Select(w => w.Outline));

        Assert.Single(floors.Slabs);
        Assert.Equal("CERAMIC-ANTISLIP", Assert.Single(floors.Finishes).Finish.Code);
        Assert.Equal(new[] { "Living room", "Kitchen", "Bedroom" }, floors.RoomFinishes.Select(p => p.Label.RoomName));
        Assert.Single(floors.Separations);
        Assert.Equal(4, floors.LevelMarks.Count);
        Assert.Empty(floors.Issues);
    }
}
