namespace Plan2BIM.Core.Geometry;

/// <summary>
/// Conversions to and from the <c>netDxf</c> vector, while the DXF reading still lives in the core.
/// They go when the drawing is read through a source of its own and the core no longer
/// references <c>netDxf</c>.
/// </summary>
public partial struct Vector2
{
    /// <summary>The netDxf vector with the same components.</summary>
    /// <param name="v">Plan2BIM vector.</param>
    public static implicit operator netDxf.Vector2(Vector2 v) => new(v.X, v.Y);

    /// <summary>The Plan2BIM vector with the same components.</summary>
    /// <param name="v">netDxf vector.</param>
    public static implicit operator Vector2(netDxf.Vector2 v) => new(v.X, v.Y);
}
