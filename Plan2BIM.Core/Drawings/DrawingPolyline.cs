using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>A vertex of a polyline.</summary>
/// <param name="Position">Position (world XY).</param>
/// <param name="Bulge">
/// Bulge of the segment that starts here, seen from above: tan of a quarter of its sweep, positive
/// counter-clockwise, 0 for a straight segment.
/// </param>
public readonly record struct DrawingVertex(Vector2 Position, double Bulge = 0);

/// <summary>A 2D polyline, its arc segments given by bulges.</summary>
/// <param name="Handle">Handle of the entity in the drawing.</param>
/// <param name="Layer">Layer name.</param>
/// <param name="Facing">How the entity lies in the plan.</param>
/// <param name="Vertices">
/// Vertices in world XY seen from above; for a <see cref="PlanFacing.Tilted"/> polyline they are
/// its own (object) coordinates, good only to say where it is.
/// </param>
/// <param name="IsClosed">Whether the polyline is flagged closed.</param>
public sealed record class DrawingPolyline(string Handle, string Layer, PlanFacing Facing, IReadOnlyList<DrawingVertex> Vertices, bool IsClosed)
    : DrawingEntity(Handle, Layer, Facing)
{
    /// <summary>The vertex positions.</summary>
    public IReadOnlyList<Vector2> Points => Vertices.Select(v => v.Position).ToList();

    /// <inheritdoc />
    public override DrawingEntity Place(PlanTransform placement) =>
        this with { Vertices = Vertices.Select(v => v with { Position = placement.Apply(v.Position) }).ToList() };

    /// <inheritdoc />
    /// <remarks>Bulges are ratios and stay as they are.</remarks>
    public override DrawingEntity Scale(double factor) =>
        this with { Vertices = Vertices.Select(v => v with { Position = v.Position * factor }).ToList() };
}
