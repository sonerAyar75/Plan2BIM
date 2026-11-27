namespace DxfToRevit.Core.Floors;

/// <summary>What <see cref="FloorInterpreter"/> made of the slabs and finishes of a drawing.</summary>
/// <param name="Slabs">Slabs to create.</param>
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
}
