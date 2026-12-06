using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Tests.Floors;

/// <summary>Room labels: their checks, and giving the rooms of the host model their finishes.</summary>
public sealed class RoomFinishTests
{
    private static FloorBoundary Square(double x, double y, double w, double h) => new(new FloorLoop(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    }));

    private static RoomFinishLabel Label(string id, double x, double y, string code = "CARPET", double thicknessMm = 20, string? name = null) =>
        new(id, $"FLOOR-FINISH-{code}-{thicknessMm / 10}", "H" + id, new Vector2(x, y), code, thicknessMm, name);

    private static FloorFinishModel Drawn(string id, FloorBoundary boundary) =>
        new(id, "FLOOR-FINISH-CERAMIC-1", "H" + id, boundary, "CERAMIC", 10);

    private static RoomFinishPlan Plan(RoomFinishLabel label) =>
        new(label, new FloorBuildUpCalculator(70).ForFinish(label.FinishThicknessMm));

    [Fact]
    public void Interpret_Labels_BuildUpChecked_LabelInDrawnFinishNotUsed()
    {
        var read = new DxfFloorReadResult(
            new[] { new SlabModel("S001", "FLOOR-STRUCTURAL-15", "HS", Square(0, 0, 10000, 5000), 150) },
            new[] { Drawn("F001", Square(5000, 0, 5000, 5000)) },
            Array.Empty<FloorIssue>())
        {
            Labels = new[]
            {
                Label("R001", 1000, 1000, name: "Living room"),
                Label("R002", 2000, 1000, "STONE", 90),
                Label("R003", 3000, 1000, "TILE", 50),
                Label("R004", 6000, 1000),
                Label("R005", 20000, 1000)
            },
            Separations = new[] { new RoomSeparationLine("HL", new Vector2(0, 2500), new Vector2(5000, 2500)) }
        };

        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(read);

        Assert.Equal(new[] { "R001", "R003", "R005" }, result.RoomFinishes.Select(p => p.Label.Id));
        Assert.Equal(50, result.RoomFinishes[0].BuildUp.ScreedThicknessMm, 6);
        Assert.Single(result.Separations);
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.FinishThickerThanBuildUp && i.Handle == "HR002");
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.ScreedTooThin && i.Handle == "HR003");
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.LabelInDrawnFinish && i.Handle == "HR004");
        Assert.Contains(result.Issues, i => i.Code == FloorIssueCode.FinishOutsideSlab && i.Handle == "HR005");
    }

    [Fact]
    public void Match_LabelsGiveTheirRoomsAFinish_ProblemsReported()
    {
        var living = new RoomOutline("101", Square(0, 0, 5000, 5000));
        var kitchen = new RoomOutline("102", Square(5000, 0, 3000, 5000));
        var bath = new RoomOutline("103", Square(8000, 0, 2000, 5000));
        var shaft = new RoomOutline("104", Square(10000, 0, 500, 500));
        var conflict = new RoomOutline("105", Square(0, 5000, 5000, 5000));
        var labels = new[]
        {
            Plan(Label("R001", 1000, 1000, name: "")),
            Plan(Label("R002", 2000, 1000, name: "Living room")),
            Plan(Label("R003", 6000, 1000, "TILE", 10, "Kitchen")),
            Plan(Label("R004", 9000, 1000, "TILE", 10, "Bath")),
            Plan(Label("R005", 1000, 6000)),
            Plan(Label("R006", 2000, 6000, "TILE", 10)),
            Plan(Label("R007", 30000, 1000))
        };
        var drawnBath = Drawn("F001", Square(8000, 0, 2000, 5000));

        RoomFinishMatch match = new RoomFinishMatcher().Match(
            new[] { living, kitchen, bath, shaft, conflict }, labels, new[] { drawnBath });

        Assert.Equal(new[] { "101", "102" }, match.Assignments.Select(a => a.Room.Id));
        Assert.Equal("Living room", match.Assignments[0].RoomName);
        Assert.Equal("CARPET", match.Assignments[0].Finish.Label.Code);
        Assert.Equal(("TILE", "Kitchen"), (match.Assignments[1].Finish.Label.Code, match.Assignments[1].RoomName));

        Assert.Contains(match.Issues, i => i.Code == FloorIssueCode.LabelInDrawnFinish && i.Handle == "HR004");
        Assert.Contains(match.Issues, i => i.Code == FloorIssueCode.RoomWithoutFinish && i.Message.Contains("104"));
        Assert.Contains(match.Issues, i => i.Code == FloorIssueCode.ConflictingLabels && i.Severity == FloorIssueSeverity.Error);
        Assert.Contains(match.Issues, i => i.Code == FloorIssueCode.LabelOutsideRooms && i.Handle == "HR007");
        Assert.Equal(4, match.Issues.Count);
    }

    [Fact]
    public void Match_LabelInNestedRooms_GoesToTheSmallest()
    {
        var hall = new RoomOutline("201", Square(0, 0, 10000, 10000));
        var closet = new RoomOutline("202", Square(4000, 4000, 1000, 1000));

        RoomFinishMatch match = new RoomFinishMatcher().Match(
            new[] { hall, closet },
            new[] { Plan(Label("R001", 1000, 1000, name: "Hall")), Plan(Label("R002", 4500, 4500, "TILE", 10, "Closet")) },
            Array.Empty<FloorFinishModel>());

        Assert.Empty(match.Issues);
        Assert.Equal(new[] { ("201", "Hall"), ("202", "Closet") }, match.Assignments.Select(a => (a.Room.Id, a.RoomName)));
    }

    [Fact]
    public void Label_NameTrimmed_InvalidValuesRejected()
    {
        Assert.Equal("Hall", Label("R001", 0, 0, name: "  Hall ").RoomName);
        Assert.Equal(string.Empty, Label("R001", 0, 0).RoomName);
        Assert.Throws<ArgumentOutOfRangeException>(() => Label("R001", 0, 0, thicknessMm: 0));
        Assert.Throws<ArgumentException>(() => Label("R001", 0, 0, code: " "));
    }
}
