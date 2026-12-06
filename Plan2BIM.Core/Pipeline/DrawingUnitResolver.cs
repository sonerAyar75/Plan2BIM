using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Walls;

namespace Plan2BIM.Core.Pipeline;

/// <summary>
/// Decides the unit a drawing is read in. The unit the file declares (<c>INSUNITS</c>) is often
/// wrong: a metric template declares millimetres and a drawing in centimetres keeps it. The wall
/// layers carry a size the drawing cannot get wrong (<c>WALL-20</c> is 20 cm thick), so the
/// distance between the faces of a wall tells the real unit.
/// </summary>
/// <remarks>
/// Order: the user's choice; else the unit the walls measure; else the unit the file declares;
/// else millimetres. No Revit API, so it is unit-tested.
/// </remarks>
public sealed class DrawingUnitResolver
{
    /// <summary>Largest relative difference between a measured and a named wall thickness.</summary>
    public const double Tolerance = 0.05;

    /// <summary>Most lines measured per wall layer, to keep large drawings fast.</summary>
    public const int MaxLinesPerLayer = 400;

    private const double ParallelSine = 0.0175; // about 1°

    private readonly WallLayerRule _wallLayerRule;

    /// <summary>Creates the resolver.</summary>
    /// <param name="wallLayerRule">Wall layer rule: which layers are walls and how thick.</param>
    /// <exception cref="ArgumentNullException"><paramref name="wallLayerRule"/> is <c>null</c>.</exception>
    public DrawingUnitResolver(WallLayerRule wallLayerRule)
    {
        _wallLayerRule = wallLayerRule ?? throw new ArgumentNullException(nameof(wallLayerRule));
    }

    /// <summary>The unit to read the drawing in.</summary>
    /// <param name="drawing">The drawing as read, in its own units, its layers read as Plan2BIM layers.</param>
    /// <param name="chosen">The user's choice; <c>null</c> or <see cref="DrawingUnit.Unknown"/> for automatic.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public DrawingUnitResolution Resolve(PlanDrawing drawing, DrawingUnit? chosen = null)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        DrawingUnit measured = Measure(drawing);
        DrawingUnit file = drawing.Unit;

        if (chosen is DrawingUnit c && c != DrawingUnit.Unknown)
            return new DrawingUnitResolution(c, DrawingUnitSource.Chosen, file, measured);
        if (measured != DrawingUnit.Unknown)
            return new DrawingUnitResolution(measured, DrawingUnitSource.Measured, file, measured);
        if (file != DrawingUnit.Unknown)
            return new DrawingUnitResolution(file, DrawingUnitSource.File, file, measured);
        return DrawingUnitResolution.AssumedMillimetres with { FileUnit = file, MeasuredUnit = measured };
    }

    /// <summary>
    /// The unit the wall thicknesses match: for each wall line, the nearest parallel line of its
    /// layer that runs alongside it votes for the unit that makes their distance the layer's
    /// thickness. A unit wins with at least two votes and more than half of them;
    /// <see cref="DrawingUnit.Unknown"/> otherwise.
    /// </summary>
    /// <param name="drawing">The drawing in its own units, its layers read as Plan2BIM layers.</param>
    public DrawingUnit Measure(PlanDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        var votes = new Dictionary<DrawingUnit, int>();

        foreach (IGrouping<string, LineSegment2D> layer in WallLines(drawing).GroupBy(l => l.Layer, l => l.Line, StringComparer.OrdinalIgnoreCase))
        {
            if (!_wallLayerRule.TryGetThicknessMm(layer.Key, out double thicknessMm) || thicknessMm <= 0)
                continue;

            List<LineSegment2D> lines = layer.Take(MaxLinesPerLayer).ToList();
            foreach (LineSegment2D line in lines)
            {
                double? distance = NearestParallel(line, lines);
                if (distance is not double d)
                    continue;

                foreach (DrawingUnit unit in DrawingUnits.Known)
                {
                    if (Math.Abs(d * DrawingUnits.Millimetres(unit) / thicknessMm - 1.0) <= Tolerance)
                        votes[unit] = votes.GetValueOrDefault(unit) + 1;
                }
            }
        }

        int total = votes.Values.Sum();
        KeyValuePair<DrawingUnit, int> best = votes.OrderByDescending(v => v.Value).FirstOrDefault();
        return best.Value >= 2 && best.Value * 2 > total ? best.Key : DrawingUnit.Unknown;
    }

    /// <summary>The straight lines on the wall layers: lines and the straight segments of polylines.</summary>
    private IEnumerable<(string Layer, LineSegment2D Line)> WallLines(PlanDrawing drawing)
    {
        foreach (DrawingEntity entity in drawing.Entities)
        {
            if (!entity.IsInPlan || !_wallLayerRule.IsWallLayer(entity.Layer))
                continue;

            if (entity is DrawingLine line && Vector2.Distance(line.Start, line.End) > 0)
            {
                yield return (line.Layer, new LineSegment2D(line.Start, line.End));
            }
            else if (entity is DrawingPolyline polyline)
            {
                IReadOnlyList<DrawingVertex> v = polyline.Vertices;
                int segments = polyline.IsClosed ? v.Count : v.Count - 1;
                for (int i = 0; i < segments; i++)
                {
                    Vector2 a = v[i].Position, b = v[(i + 1) % v.Count].Position;
                    if (v[i].Bulge == 0 && Vector2.Distance(a, b) > 0)
                        yield return (polyline.Layer, new LineSegment2D(a, b));
                }
            }
        }
    }

    /// <summary>
    /// Distance to the nearest other line that is parallel and runs alongside (the foot of its
    /// midpoint falls on this line); <c>null</c> when there is none.
    /// </summary>
    private static double? NearestParallel(LineSegment2D line, IReadOnlyList<LineSegment2D> lines)
    {
        Vector2 direction = line.End - line.Start;
        double length = line.Length;
        Vector2 unit = direction / length;
        double? nearest = null;

        foreach (LineSegment2D other in lines)
        {
            if (ReferenceEquals(other, line))
                continue;

            Vector2 otherDirection = other.End - other.Start;
            double otherLength = other.Length;
            if (otherLength <= 0 || Math.Abs(Cross(unit, otherDirection / otherLength)) > ParallelSine)
                continue;

            Vector2 mid = (other.Start + other.End) / 2;
            double along = Vector2.DotProduct(mid - line.Start, unit);
            if (along < 0 || along > length)
                continue;

            double distance = Math.Abs(Cross(unit, mid - line.Start));
            if (distance > 1e-9 && (nearest is null || distance < nearest))
                nearest = distance;
        }

        return nearest;
    }

    private static double Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
