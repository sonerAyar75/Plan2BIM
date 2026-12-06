using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>
/// An entity of a <see cref="PlanDrawing"/>: what the readers of Plan2BIM read, whatever library
/// or file format the drawing came from.
/// </summary>
/// <remarks>
/// Coordinates are world coordinates seen from above, in the units of the drawing (millimetres once
/// the analysis has scaled it, <see cref="PlanDrawing.InMillimetres"/>), also for an entity drawn from below
/// (<see cref="PlanFacing.Down"/>); a drawing source converts them. Inside a
/// <see cref="DrawingBlock"/> they are block coordinates.
/// </remarks>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
public abstract record class DrawingEntity(string Handle, string Layer, PlanFacing Facing)
{
    /// <summary>Whether the entity lies in a plane parallel to the plan (not <see cref="PlanFacing.Tilted"/>).</summary>
    public bool IsInPlan => Facing != PlanFacing.Tilted;

    /// <summary>The entity moved by a placement.</summary>
    /// <param name="placement">Rotation and translation in the plan.</param>
    public abstract DrawingEntity Place(PlanTransform placement);

    /// <summary>The entity scaled about the drawing origin, to turn drawing units into millimetres.</summary>
    /// <param name="factor">Millimetres per drawing unit; positive.</param>
    public abstract DrawingEntity Scale(double factor);
}
