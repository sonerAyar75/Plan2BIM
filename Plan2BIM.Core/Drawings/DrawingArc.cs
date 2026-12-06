using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>A circular arc, counter-clockwise seen from above.</summary>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
/// <param name="Arc">The arc in world XY, counter-clockwise seen from above.</param>
public sealed record class DrawingArc(string Handle, string Layer, PlanFacing Facing, Arc2D Arc)
    : DrawingEntity(Handle, Layer, Facing)
{
    /// <inheritdoc />
    public override DrawingEntity Place(PlanTransform placement) =>
        this with
        {
            Arc = Arc with
            {
                Center = placement.Apply(Arc.Center),
                StartAngle = Arc2D.Normalize(Arc.StartAngle + placement.AngleRadians)
            }
        };

    /// <inheritdoc />
    public override DrawingEntity Scale(double factor) =>
        this with { Arc = Arc with { Center = Arc.Center * factor, Radius = Arc.Radius * factor } };
}
