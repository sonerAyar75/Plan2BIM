using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using netDxf.Entities;
using netDxf;

namespace Plan2BIM.Core.Dxf;

/// <summary>
/// Plan (world XY) coordinates of DXF entities whose geometry is stored in their own object
/// coordinate system (OCS).
/// </summary>
/// <remarks>
/// A <c>LWPOLYLINE</c> keeps its vertices in the OCS of its normal (extrusion direction). For a
/// polyline drawn in a UCS seen from below, or exploded from a mirrored block, the normal is −Z and the OCS X axis points the
/// other way, so the raw vertices are mirrored; read raw, such a column or floor lands on the other
/// side of the plan. The vertices are therefore transformed to world coordinates, and the bulges
/// change sign, as an arc that runs counter-clockwise seen along −Z runs clockwise seen from above.
/// <c>LINE</c> end points and <c>CIRCLE</c> centres are already in world coordinates
/// (<see cref="Line.StartPoint"/>, <see cref="Circle.Center"/>), so lines need no conversion and
/// circles only need their normal checked. Entities whose normal is not ±Z do not lie in the plan.
/// </remarks>
public static class DxfPlanCoordinates
{
    /// <summary>Largest deviation of the normal from ±Z that still counts as lying in the plan.</summary>
    public const double NormalTolerance = 1e-6;

    /// <summary>Whether an entity with this normal lies in a plane parallel to world XY.</summary>
    /// <param name="normal">Entity normal (extrusion direction).</param>
    public static bool IsInPlan(Vector3 normal)
    {
        double length = normal.Modulus();
        return length > 0 && Math.Abs(Math.Abs(normal.Z / length) - 1.0) <= NormalTolerance;
    }

    /// <summary>
    /// Reads the vertices of a 2D polyline in world XY, with the bulge of the segment that starts
    /// at each vertex as seen from above.
    /// </summary>
    /// <param name="polyline">Polyline.</param>
    /// <param name="vertices">Vertices in world XY (empty when the polyline is not in the plan).</param>
    /// <param name="bulges">Bulges seen from above (+Z), one per vertex.</param>
    /// <returns><c>false</c> when the polyline does not lie in the plan (see <see cref="IsInPlan"/>).</returns>
    /// <exception cref="ArgumentNullException"><paramref name="polyline"/> is <c>null</c>.</exception>
    public static bool TryGetPlanVertices(Polyline2D polyline, out List<Vector2> vertices, out List<double> bulges)
    {
        ArgumentNullException.ThrowIfNull(polyline);

        vertices = new List<Vector2>();
        bulges = new List<double>();
        if (!IsInPlan(polyline.Normal))
            return false;

        Vector3 normal = Vector3.Normalize(polyline.Normal);
        bool fromBelow = normal.Z < 0;
        foreach (Polyline2DVertex vertex in polyline.Vertexes)
        {
            Vector3 world = MathHelper.Transform(
                new Vector3(vertex.Position.X, vertex.Position.Y, polyline.Elevation),
                normal,
                CoordinateSystem.Object,
                CoordinateSystem.World);
            vertices.Add(new Vector2(world.X, world.Y));
            bulges.Add(fromBelow ? -vertex.Bulge : vertex.Bulge);
        }

        return true;
    }
}
