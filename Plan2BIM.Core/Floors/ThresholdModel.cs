using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Floors;

/// <summary>
/// The doorway of a door or passage, under which the wall is open down to the slab: it gets a
/// threshold of screed and finish, as wide as the opening and as deep as the wall.
/// </summary>
/// <param name="OpeningId">Id of the door or passage (for example <c>D001</c>).</param>
/// <param name="Handle">Drawing handle of the opening marker.</param>
/// <param name="Boundary">The doorway in the plan: opening width × wall thickness.</param>
/// <param name="SwingPointMm">A point in the room the leaf opens into, just past the wall face.</param>
/// <param name="OtherPointMm">A point in the room on the other side.</param>
public sealed record class ThresholdModel(
    string OpeningId,
    string Handle,
    FloorBoundary Boundary,
    Vector2 SwingPointMm,
    Vector2 OtherPointMm);
