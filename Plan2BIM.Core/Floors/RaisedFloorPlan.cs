namespace Plan2BIM.Core.Floors;

/// <summary>
/// A raised floor found by <see cref="RaisedFloorPlanner"/>, such as a sculpture base or a stage:
/// a top finish, optionally a side cladding, and a body under them.
/// </summary>
/// <param name="Top">The outermost outline: the top finish, its material and thickness from its layer.</param>
/// <param name="Side">The side cladding's outer face, its material and thickness from its layer; <c>null</c> without one.</param>
/// <param name="Label">The label standing on the top, which names it; <c>null</c> without one.</param>
/// <param name="LevelOffsetMm">Finished floor of the top above the storey's, from the level marks on it, in millimetres.</param>
/// <param name="Step">The concrete body: a slab step drawn on a slab layer; <c>null</c> for a fill body.</param>
/// <param name="BodyOutline">Outline of the body: the step's, the drawn fill's or the one worked out from the side cladding or the top.</param>
/// <param name="FillCode">Material of a fill body (<c>BRICK</c>, or <c>FILL</c> when none is drawn); <c>null</c> for a concrete body.</param>
/// <param name="FillDrawn">Whether the fill body is drawn on a fill layer (otherwise it is worked out).</param>
/// <param name="FillHandle">Drawing handle of the drawn fill outline, or of the top when the fill is worked out.</param>
/// <param name="OverhangMm">How far the top reaches beyond the side cladding (or the body without one), in millimetres.</param>
/// <param name="MortarMm">Gap between the side cladding and the body (mortar), in millimetres; 0 without a side cladding.</param>
public sealed record class RaisedFloorPlan(
    FloorFinishModel Top,
    FloorFinishModel? Side,
    RoomFinishLabel? Label,
    double LevelOffsetMm,
    SlabStepPlan? Step,
    FloorLoop BodyOutline,
    string? FillCode,
    bool FillDrawn,
    string FillHandle,
    double OverhangMm,
    double MortarMm)
{
    /// <summary>Name for messages and the summary: the label's text, or the top's id.</summary>
    public string Name => Label is { RoomName.Length: > 0 } label ? label.RoomName : Top.Id;

    /// <summary>
    /// The outline the room's finish is laid around: the body's. The room's finish runs under the side
    /// cladding, which stands on the finished floor; the top may reach over it beyond the cladding.
    /// </summary>
    public FloorLoop FootOutline => BodyOutline;
}
