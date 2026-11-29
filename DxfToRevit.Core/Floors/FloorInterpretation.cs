namespace DxfToRevit.Core.Floors;

/// <summary>What <see cref="FloorInterpreter"/> made of the slabs and finishes of a drawing.</summary>
/// <param name="Slabs">Slabs to create, slab steps last.</param>
/// <param name="Finishes">Finishes drawn as outlines to create, with their build-up.</param>
/// <param name="Issues">Reading and checking issues; errors name the floors that are left out.</param>
public sealed record class FloorInterpretation(
    IReadOnlyList<SlabModel> Slabs,
    IReadOnlyList<FloorFinishPlan> Finishes,
    IReadOnlyList<FloorIssue> Issues)
{
    /// <summary>Room labels to lay over their rooms, with their build-up (see <see cref="RoomFinishMatcher"/>).</summary>
    public IReadOnlyList<RoomFinishPlan> RoomFinishes { get; init; } = Array.Empty<RoomFinishPlan>();

    /// <summary>Lines that close rooms where there is no wall.</summary>
    public IReadOnlyList<RoomSeparationLine> Separations { get; init; } = Array.Empty<RoomSeparationLine>();

    /// <summary>Level marks of the drawing; those in rooms are applied once the rooms are known.</summary>
    public IReadOnlyList<LevelMark> LevelMarks { get; init; } = Array.Empty<LevelMark>();

    /// <summary>The finished floor of the storey as the level marks give it (<see cref="LevelMarkPlanner.Datum"/>); <c>null</c> without marks.</summary>
    public double? LevelDatumMm { get; init; }

    /// <summary>
    /// Slab steps (<see cref="SlabStepPlanner"/>): lowered or raised parts cut from their slabs; their
    /// slabs are in <see cref="Slabs"/> too, after the slabs of the storey.
    /// </summary>
    public IReadOnlyList<SlabStepPlan> SlabSteps { get; init; } = Array.Empty<SlabStepPlan>();

    /// <summary>The drawn finish outlines that are not part of a raised floor (the ordinary drawn finishes).</summary>
    public IReadOnlyList<FloorFinishModel> DrawnFinishes { get; init; } = Array.Empty<FloorFinishModel>();

    /// <summary>Raised floors (<see cref="RaisedFloorPlanner"/>): a top, a side cladding and a body each.</summary>
    public IReadOnlyList<RaisedFloorPlan> RaisedFloors { get; init; } = Array.Empty<RaisedFloorPlan>();

    /// <summary>Sloped areas (<see cref="FloorSlopePlanner"/>): showers falling to a drain, each a floor of its own.</summary>
    public IReadOnlyList<FloorSlopePlan> Slopes { get; init; } = Array.Empty<FloorSlopePlan>();

    /// <summary>Ramps (<see cref="FloorRampPlanner"/>): planes rising along their running lines, with their bodies.</summary>
    public IReadOnlyList<FloorRampPlan> Ramps { get; init; } = Array.Empty<FloorRampPlan>();
}
