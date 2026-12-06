using Plan2BIM.Core.Floors;
using Plan2BIM.Revit.Common;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Revit.Floors;

/// <summary>
/// Converts a <see cref="FloorCreationRequest"/> to <see cref="FloorCreateArgs"/>: millimetres to
/// feet, and every DXF bulge to an arc through its middle point. Has no Revit API dependency.
/// </summary>
public sealed class FloorCreateArgsMapper
{
    /// <summary>Bulges smaller than this are straight edges.</summary>
    public const double StraightBulge = 1e-9;

    /// <summary>Maps a request.</summary>
    /// <param name="request">Floor request.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="request"/> is <c>null</c>.</exception>
    public FloorCreateArgs Map(FloorCreationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);

        return new FloorCreateArgs(
            request.Id,
            request.IsStructural,
            request.LevelName,
            LengthUnitConverter.MmToFeet(request.TopOffsetMm),
            Edges(request.Boundary.Outer),
            request.Boundary.Holes.Select(h => Edges(h)).ToList(),
            request.Type,
            FloorTypeNaming.LayerName(request.Type))
        {
            Comment = request.Comment,
            Cladding = request.EdgeCladding is FloorEdgeCladding c
                ? new FloorEdgeCladdingArgs(c.Code, c.TemplateTypeKey, Ft(c.ThicknessMm), Ft(c.TopBelowFloorTopMm), Ft(c.HeightMm),
                    Ft(c.InsetMm), c.ThicknessMm, c.HeightMm)
                : null,
            Shape = request.Shape is FloorShape s
                ? new FloorShapeArgs(
                    s.LowPoints.Select(p => (Ft(p.X), Ft(p.Y))).ToList(),
                    Ft(s.FallMm),
                    s.SplitLines.Select(l => ((Ft(l.From.X), Ft(l.From.Y)), (Ft(l.To.X), Ft(l.To.Y)))).ToList(),
                    s.EdgeOffsets?.Select(e => ((Ft(e.Point.X), Ft(e.Point.Y)), Ft(e.OffsetMm))).ToList())
                : null,
            Slope = request.Slope is FloorSlopeArrow a
                ? new FloorSlopeArrowArgs(Ft(a.Tail.X), Ft(a.Tail.Y), Ft(a.Head.X), Ft(a.Head.Y), a.Ratio)
                : null
        };
    }

    /// <summary>The edges of a loop in feet.</summary>
    /// <param name="loop">Floor loop in millimetres.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="loop"/> is <c>null</c>.</exception>
    public static IReadOnlyList<FloorCurveArgs> Edges(FloorLoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);

        var edges = new List<FloorCurveArgs>(loop.Vertices.Count);
        for (int i = 0; i < loop.Vertices.Count; i++)
        {
            Vector2 start = loop.Vertices[i];
            Vector2 end = loop.Vertices[(i + 1) % loop.Vertices.Count];
            double bulge = loop.Bulges[i];

            if (Math.Abs(bulge) < StraightBulge)
            {
                edges.Add(new FloorCurveArgs(Ft(start.X), Ft(start.Y), Ft(end.X), Ft(end.Y)));
                continue;
            }

            Vector2 middle = ArcMiddle(start, end, bulge);
            edges.Add(new FloorCurveArgs(Ft(start.X), Ft(start.Y), Ft(end.X), Ft(end.Y), Ft(middle.X), Ft(middle.Y)));
        }

        return edges;
    }

    /// <summary>
    /// The middle point of the arc from <paramref name="start"/> to <paramref name="end"/> with a DXF
    /// bulge: the sagitta (bulge × half chord) to the right of the chord for a counter-clockwise arc.
    /// </summary>
    /// <param name="start">Start point.</param>
    /// <param name="end">End point.</param>
    /// <param name="bulge">DXF bulge (positive for counter-clockwise).</param>
    public static Vector2 ArcMiddle(Vector2 start, Vector2 end, double bulge)
    {
        double dx = end.X - start.X;
        double dy = end.Y - start.Y;
        double chord = Math.Sqrt(dx * dx + dy * dy);
        if (chord < 1e-12)
            return start;

        double sagitta = bulge * chord / 2.0;
        return new Vector2(
            (start.X + end.X) / 2.0 + dy / chord * sagitta,
            (start.Y + end.Y) / 2.0 - dx / chord * sagitta);
    }

    private static double Ft(double mm) => LengthUnitConverter.MmToFeet(mm);
}
