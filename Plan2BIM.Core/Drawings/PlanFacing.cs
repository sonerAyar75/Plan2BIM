namespace Plan2BIM.Core.Drawings;

/// <summary>How an entity lies in the plan: seen from above, from below, or not in the plan at all.</summary>
/// <remarks>
/// A CAD entity has a normal (extrusion direction). Drawn in the plan its normal is +Z; drawn in a
/// UCS seen from below, or exploded from a mirrored block, it is −Z. A drawing source gives the
/// geometry of both in world coordinates seen from above, so a reader only has to skip
/// <see cref="Tilted"/> entities.
/// </remarks>
public enum PlanFacing
{
    /// <summary>Normal +Z: drawn in the plan, seen from above.</summary>
    Up,

    /// <summary>Normal −Z: drawn in the plan, seen from below.</summary>
    Down,

    /// <summary>Normal neither +Z nor −Z: the entity does not lie in a plane parallel to the plan.</summary>
    Tilted
}

/// <summary>The <see cref="PlanFacing"/> of a normal.</summary>
public static class PlanFacings
{
    /// <summary>Largest deviation of the unit normal from ±Z that still counts as lying in the plan.</summary>
    public const double NormalTolerance = 1e-6;

    /// <summary>How an entity with this normal lies in the plan.</summary>
    /// <param name="x">X of the normal.</param>
    /// <param name="y">Y of the normal.</param>
    /// <param name="z">Z of the normal.</param>
    public static PlanFacing Of(double x, double y, double z)
    {
        double length = Math.Sqrt(x * x + y * y + z * z);
        if (!(length > 0) || Math.Abs(Math.Abs(z / length) - 1.0) > NormalTolerance)
            return PlanFacing.Tilted;
        return z > 0 ? PlanFacing.Up : PlanFacing.Down;
    }
}
