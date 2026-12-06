using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Tests.Floors;

/// <summary>Checks of slabs and finishes, and the screed of every finish.</summary>
public sealed class FloorInterpreterTests
{
    private static FloorBoundary Square(double x, double y, double w, double h) => new(new FloorLoop(new[]
    {
        new Vector2(x, y), new Vector2(x + w, y), new Vector2(x + w, y + h), new Vector2(x, y + h)
    }));

    private static SlabModel Slab(string id, FloorBoundary boundary) =>
        new(id, "FLOOR-STRUCTURAL-15", "H" + id, boundary, 150);

    private static FloorFinishModel Finish(string id, FloorBoundary boundary, double thicknessMm = 20) =>
        new(id, "FLOOR-FINISH-CARPET-2", "H" + id, boundary, "CARPET", thicknessMm);

    private static FloorInterpretation Interpret(
        IReadOnlyList<SlabModel> slabs,
        IReadOnlyList<FloorFinishModel> finishes,
        double buildUpMm = 70) =>
        new FloorInterpreter(new FloorBuildUpCalculator(buildUpMm))
            .Interpret(new DxfFloorReadResult(slabs, finishes, Array.Empty<FloorIssue>()));

    [Fact]
    public void AdjacentRoomsOnOneSlab_NoIssues_ScreedWorkedOut()
    {
        var slab = Slab("S001", Square(0, 0, 10000, 5000));
        var carpet = Finish("F001", Square(0, 0, 5000, 5000), 20);
        var ceramic = Finish("F002", Square(5000, 0, 5000, 5000), 10);

        FloorInterpretation result = Interpret(new[] { slab }, new[] { carpet, ceramic });

        Assert.Empty(result.Issues);
        Assert.Single(result.Slabs);
        Assert.Equal(2, result.Finishes.Count);
        Assert.Equal(50, result.Finishes[0].BuildUp.ScreedThicknessMm, 6);
        Assert.Equal(60, result.Finishes[1].BuildUp.ScreedThicknessMm, 6);
    }

    [Fact]
    public void FinishBetweenWallFaces_NoWarning_FinishUnderWall_Warned()
    {
        // A 200 mm wall along y = 5000..5200; one room ends at its face, one is drawn to the wall axis.
        IReadOnlyList<Vector2> wall = Square(0, 5000, 10000, 200).Outer.Points;
        var toFace = Finish("F001", Square(0, 0, 5000, 5000));
        var nearFace = Finish("F002", Square(5000, 0, 5000, 5003)); // 3 mm into the wall: drawing tolerance
        var toAxis = Finish("F003", Square(0, 5200, 5000, 3000));
        var underWall = Finish("F004", Square(5000, 5100, 5000, 3000));

        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(
            new DxfFloorReadResult(Array.Empty<SlabModel>(), new[] { toFace, nearFace, toAxis, underWall }, Array.Empty<FloorIssue>()),
            new[] { wall });

        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.FinishUnderWall, issue.Code);
        Assert.Equal("HF004", issue.Handle);
        Assert.Equal(FloorIssueSeverity.Warning, issue.Severity);
        Assert.Equal(4, result.Finishes.Count);
    }

    [Fact]
    public void OverlappingFinishes_BothLeftOut()
    {
        var a = Finish("F001", Square(0, 0, 5000, 5000));
        var b = Finish("F002", Square(4000, 0, 5000, 5000));
        var c = Finish("F003", Square(20000, 0, 1000, 1000));

        FloorInterpretation result = Interpret(Array.Empty<SlabModel>(), new[] { a, b, c });

        Assert.Equal("F003", Assert.Single(result.Finishes).Finish.Id);
        Assert.Equal(2, result.Issues.Count(i => i.Code == FloorIssueCode.Overlapping));
    }

    [Fact]
    public void IdenticalFinishes_Overlap()
    {
        var a = Finish("F001", Square(0, 0, 5000, 5000));
        var b = Finish("F002", Square(0, 0, 5000, 5000));

        Assert.Empty(Interpret(Array.Empty<SlabModel>(), new[] { a, b }).Finishes);
    }

    [Fact]
    public void FinishInsideAnotherFinish_Overlap()
    {
        var a = Finish("F001", Square(0, 0, 5000, 5000));
        var b = Finish("F002", Square(1000, 1000, 1000, 1000));

        Assert.Empty(Interpret(Array.Empty<SlabModel>(), new[] { a, b }).Finishes);
    }

    [Fact]
    public void FinishInHoleOfAnotherFinish_NoOverlap()
    {
        var hole = new FloorLoop(new[]
        {
            new Vector2(1000, 1000), new Vector2(2000, 1000), new Vector2(2000, 2000), new Vector2(1000, 2000)
        });
        var a = Finish("F001", new FloorBoundary(Square(0, 0, 5000, 5000).Outer, new[] { hole }));
        var b = Finish("F002", Square(1000, 1000, 1000, 1000));

        FloorInterpretation result = Interpret(Array.Empty<SlabModel>(), new[] { a, b });

        Assert.Equal(2, result.Finishes.Count);
        Assert.Empty(result.Issues);
    }

    [Fact]
    public void OverlappingSlabs_BothLeftOut()
    {
        var a = Slab("S001", Square(0, 0, 5000, 5000));
        var b = Slab("S002", Square(2500, 2500, 5000, 5000));

        FloorInterpretation result = Interpret(new[] { a, b }, Array.Empty<FloorFinishModel>());

        Assert.Empty(result.Slabs);
        Assert.Equal(2, result.Issues.Count);
    }

    [Fact]
    public void FinishThickerThanBuildUp_Error()
    {
        var finish = Finish("F001", Square(0, 0, 1000, 1000), 80);

        FloorInterpretation result = Interpret(Array.Empty<SlabModel>(), new[] { finish });

        Assert.Empty(result.Finishes);
        FloorIssue issue = Assert.Single(result.Issues);
        Assert.Equal(FloorIssueCode.FinishThickerThanBuildUp, issue.Code);
        Assert.Equal(FloorIssueSeverity.Error, issue.Severity);
    }

    [Fact]
    public void ThinScreed_Warning_FinishKept()
    {
        var finish = Finish("F001", Square(0, 0, 1000, 1000), 50);

        FloorInterpretation result = Interpret(Array.Empty<SlabModel>(), new[] { finish });

        Assert.Single(result.Finishes);
        Assert.Equal(FloorIssueCode.ScreedTooThin, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public void FinishPartlyOffSlab_Warning()
    {
        var slab = Slab("S001", Square(0, 0, 5000, 5000));
        var finish = Finish("F001", Square(4000, 0, 2000, 2000));

        FloorInterpretation result = Interpret(new[] { slab }, new[] { finish });

        Assert.Single(result.Finishes);
        Assert.Equal(FloorIssueCode.FinishOutsideSlab, Assert.Single(result.Issues).Code);
    }

    [Fact]
    public void NoSlabsInDrawing_FinishNotCheckedAgainstSlabs()
    {
        var finish = Finish("F001", Square(0, 0, 2000, 2000));

        Assert.Empty(Interpret(Array.Empty<SlabModel>(), new[] { finish }).Issues);
    }

    [Fact]
    public void ReadIssues_AreKept()
    {
        var readIssue = FloorIssue.Warning(FloorIssueCode.NotClosed, "H1", Vector2.Zero, "open");
        var read = new DxfFloorReadResult(Array.Empty<SlabModel>(), Array.Empty<FloorFinishModel>(), new[] { readIssue });

        FloorInterpretation result = new FloorInterpreter(new FloorBuildUpCalculator(70)).Interpret(read);

        Assert.Same(readIssue, Assert.Single(result.Issues));
    }
}
