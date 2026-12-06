using Vector2 = Plan2BIM.Core.Geometry.Vector2;
using Plan2BIM.Core.Geometry;
using netDxf.Entities;
using netDxf;

namespace Plan2BIM.Core.Dxf;

/// <summary>Reads the plan geometry of a DXF document: lines, and on given layers arcs, circles and polylines.</summary>
public sealed class DxfGeometryReader
{
    /// <summary>Reads every LINE entity.</summary>
    /// <param name="document">Loaded DXF document.</param>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public IReadOnlyList<DxfLineModel> ReadLines(DxfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);

        var result = new List<DxfLineModel>();

        foreach (Line line in document.Entities.Lines)
        {
            var start = new Vector2(line.StartPoint.X, line.StartPoint.Y);
            var end = new Vector2(line.EndPoint.X, line.EndPoint.Y);
            var geometry = new LineSegment2D(start, end);

            result.Add(new DxfLineModel(
                geometry,
                line.Layer.Name,
                line.Handle));
        }

        return result;
    }

    /// <summary>
    /// Reads the arcs and circles on some layers, and the polylines there: their straight
    /// segments as lines, their arc segments as arcs. Entities not lying in the plan (normal not ±Z)
    /// are skipped; one drawn from below (normal −Z) is mirrored back into world coordinates.
    /// </summary>
    /// <param name="document">Loaded DXF document.</param>
    /// <param name="onLayer">Which layers to read.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public (IReadOnlyList<DxfLineModel> Lines, IReadOnlyList<DxfArcModel> Arcs) ReadCurves(DxfDocument document, Func<string?, bool> onLayer)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(onLayer);

        var lines = new List<DxfLineModel>();
        var arcs = new List<DxfArcModel>();

        foreach (Arc arc in document.Entities.Arcs.Where(a => onLayer(a.Layer?.Name) && DxfPlanCoordinates.IsInPlan(a.Normal)))
        {
            bool mirrored = arc.Normal.Z < 0;
            var center = new Vector2(mirrored ? -arc.Center.X : arc.Center.X, arc.Center.Y);
            double start = DegreesToRadians(arc.StartAngle), end = DegreesToRadians(arc.EndAngle);
            Arc2D geometry = mirrored
                ? Arc2D.FromAngles(center, arc.Radius, Math.PI - end, Math.PI - start)
                : Arc2D.FromAngles(center, arc.Radius, start, end);
            arcs.Add(new DxfArcModel(geometry, arc.Layer.Name, arc.Handle));
        }

        foreach (Circle circle in document.Entities.Circles.Where(c => onLayer(c.Layer?.Name) && DxfPlanCoordinates.IsInPlan(c.Normal)))
        {
            var center = new Vector2(circle.Normal.Z < 0 ? -circle.Center.X : circle.Center.X, circle.Center.Y);
            arcs.Add(new DxfArcModel(new Arc2D(center, circle.Radius, 0, Arc2D.FullTurn), circle.Layer.Name, circle.Handle));
        }

        foreach (Polyline2D poly in document.Entities.Polylines2D.Where(p => onLayer(p.Layer?.Name)))
        {
            if (!DxfPlanCoordinates.TryGetPlanVertices(poly, out List<Vector2> vertices, out List<double> bulges))
                continue;

            int count = poly.IsClosed ? vertices.Count : vertices.Count - 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = vertices[i], b = vertices[(i + 1) % vertices.Count];
                if (Vector2.Distance(a, b) < 1e-6)
                    continue;

                double bulge = bulges[i];
                if (Math.Abs(bulge) < 1e-9)
                    lines.Add(new DxfLineModel(new LineSegment2D(a, b), poly.Layer!.Name, poly.Handle));
                else
                    arcs.Add(new DxfArcModel(FromBulge(a, b, bulge), poly.Layer!.Name, poly.Handle));
            }
        }

        return (lines, arcs);
    }

    /// <summary>The arc of a polyline segment from <paramref name="a"/> to <paramref name="b"/> with a bulge (positive counter-clockwise).</summary>
    /// <param name="a">Start of the segment.</param>
    /// <param name="b">End of the segment.</param>
    /// <param name="bulge">Bulge: tan of a quarter of the sweep, positive counter-clockwise.</param>
    public static Arc2D FromBulge(Vector2 a, Vector2 b, double bulge)
    {
        // A clockwise segment is the counter-clockwise arc from its end to its start.
        if (bulge < 0)
            (a, b, bulge) = (b, a, -bulge);

        double sweep = 4 * Math.Atan(bulge);
        double chord = Vector2.Distance(a, b);
        double radius = chord / (2 * Math.Sin(sweep / 2));
        Vector2 mid = Vector2.MidPoint(a, b);
        Vector2 direction = (b - a) / chord;
        var left = new Vector2(-direction.Y, direction.X);
        double toCenter = radius * Math.Cos(sweep / 2);
        Vector2 center = mid + left * toCenter;
        double start = Math.Atan2(a.Y - center.Y, a.X - center.X);
        return new Arc2D(center, radius, Arc2D.Normalize(start), sweep);
    }

    private static double DegreesToRadians(double degrees) => degrees * Math.PI / 180.0;
}
