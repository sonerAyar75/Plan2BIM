namespace DxfToRevit.Core.Floors;

/// <summary>What <see cref="DxfFloorReader"/> found in a drawing.</summary>
/// <param name="Slabs">Structural slabs.</param>
/// <param name="Finishes">Floor finishes drawn as outlines.</param>
/// <param name="Issues">Layers that could not be read and open polylines.</param>
public sealed record class DxfFloorReadResult(
    IReadOnlyList<SlabModel> Slabs,
    IReadOnlyList<FloorFinishModel> Finishes,
    IReadOnlyList<FloorIssue> Issues)
{
    /// <summary>Texts on finish layers: the finish of the room each one stands in.</summary>
    public IReadOnlyList<RoomFinishLabel> Labels { get; init; } = Array.Empty<RoomFinishLabel>();

    /// <summary>Lines that close rooms where there is no wall.</summary>
    public IReadOnlyList<RoomSeparationLine> Separations { get; init; } = Array.Empty<RoomSeparationLine>();

    /// <summary>Level marks: the finished floor level of the area each one stands in.</summary>
    public IReadOnlyList<LevelMark> LevelMarks { get; init; } = Array.Empty<LevelMark>();

    /// <summary>Outlines on the zone layers: parts of rooms with a finish of their own, given by their labels.</summary>
    public IReadOnlyList<FloorZoneOutline> Zones { get; init; } = Array.Empty<FloorZoneOutline>();

    /// <summary>
    /// Levels written on slab layers: how far the slab drops (or rises) in the outline each one
    /// stands in, relative to the slab around it (see <see cref="SlabStepPlanner"/>).
    /// </summary>
    public IReadOnlyList<LevelMark> SlabLevels { get; init; } = Array.Empty<LevelMark>();

    /// <summary>Outlines on the fill layers: bodies of raised floors built on the slab (see <see cref="RaisedFloorPlanner"/>).</summary>
    public IReadOnlyList<FloorFillOutline> Fills { get; init; } = Array.Empty<FloorFillOutline>();

    /// <summary>Closed outlines on the slope layers: sloped areas and their drains (see <see cref="FloorSlopePlanner"/>).</summary>
    public IReadOnlyList<FloorSlopeOutline> Slopes { get; init; } = Array.Empty<FloorSlopeOutline>();

    /// <summary>Lines on the slope layers: creases of the sloped areas.</summary>
    public IReadOnlyList<FloorSlopeLine> SlopeLines { get; init; } = Array.Empty<FloorSlopeLine>();

    /// <summary>Closed outlines on the ramp layers: ramps (see <see cref="FloorRampPlanner"/>).</summary>
    public IReadOnlyList<FloorSlopeOutline> Ramps { get; init; } = Array.Empty<FloorSlopeOutline>();

    /// <summary>Lines on the ramp layers: running lines of the ramps, from one end to the other.</summary>
    public IReadOnlyList<FloorSlopeLine> RampLines { get; init; } = Array.Empty<FloorSlopeLine>();
}
