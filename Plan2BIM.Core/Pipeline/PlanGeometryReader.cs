using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Pipeline;

/// <summary>Reads the plan geometry of a drawing: lines, and on given layers arcs, circles and polylines.</summary>
public sealed class PlanGeometryReader
{
    /// <summary>Reads every line.</summary>
    /// <param name="drawing">The drawing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public IReadOnlyList<PlanLineModel> ReadLines(PlanDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);

        return drawing.OfType<DrawingLine>()
            .Select(line => new PlanLineModel(new LineSegment2D(line.Start, line.End), line.Layer, line.Handle))
            .ToList();
    }

    /// <summary>
    /// Reads the arcs and circles on some layers, and the polylines there: their straight
    /// segments as lines, their arc segments as arcs. Entities not lying in the plan are skipped.
    /// </summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="onLayer">Which layers to read.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public (IReadOnlyList<PlanLineModel> Lines, IReadOnlyList<PlanArcModel> Arcs) ReadCurves(PlanDrawing drawing, Func<string?, bool> onLayer)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(onLayer);

        var lines = new List<PlanLineModel>();
        var arcs = new List<PlanArcModel>();

        foreach (DrawingArc arc in drawing.OfType<DrawingArc>().Where(a => onLayer(a.Layer) && a.IsInPlan))
            arcs.Add(new PlanArcModel(arc.Arc, arc.Layer, arc.Handle));

        foreach (DrawingCircle circle in drawing.OfType<DrawingCircle>().Where(c => onLayer(c.Layer) && c.IsInPlan))
            arcs.Add(new PlanArcModel(new Arc2D(circle.Center, circle.Radius, 0, Arc2D.FullTurn), circle.Layer, circle.Handle));

        foreach (DrawingPolyline poly in drawing.OfType<DrawingPolyline>().Where(p => onLayer(p.Layer) && p.IsInPlan))
        {
            IReadOnlyList<DrawingVertex> vertices = poly.Vertices;
            int count = poly.IsClosed ? vertices.Count : vertices.Count - 1;
            for (int i = 0; i < count; i++)
            {
                Vector2 a = vertices[i].Position, b = vertices[(i + 1) % vertices.Count].Position;
                if (Vector2.Distance(a, b) < 1e-6)
                    continue;

                double bulge = vertices[i].Bulge;
                if (Math.Abs(bulge) < 1e-9)
                    lines.Add(new PlanLineModel(new LineSegment2D(a, b), poly.Layer, poly.Handle));
                else
                    arcs.Add(new PlanArcModel(FromBulge(a, b, bulge), poly.Layer, poly.Handle));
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
}
