using DxfToRevit.Core.Dxf;
using DxfToRevit.Core.Geometry;

namespace DxfToRevit.Core.Walls;

/// <summary>
/// Pairs the arcs and circles of the wall layers into curved walls: like straight walls, a curved
/// wall is drawn by its two faces, two concentric arcs on one wall layer whose radii differ by the
/// layer's thickness. The wall runs where both faces are drawn (their angular overlap); its centre
/// line is the arc between them.
/// </summary>
/// <remarks>
/// Centres within <see cref="CenterToleranceMm"/> count as the same, a radius difference within
/// <see cref="ThicknessToleranceMm"/> of the thickness as a pair. Each arc pairs with the arc that
/// overlaps it most. A full circle pair is split into two halves, as Revit makes no closed wall in
/// one piece. Arcs left without a pair are reported.
/// </remarks>
public sealed class CurvedWallFinder
{
    private readonly WallLayerRule _layerRule;

    /// <summary>Creates the finder.</summary>
    /// <param name="layerRule">Wall layer rule, which gives the thickness of a layer.</param>
    /// <exception cref="ArgumentNullException"><paramref name="layerRule"/> is <c>null</c>.</exception>
    public CurvedWallFinder(WallLayerRule layerRule)
    {
        _layerRule = layerRule ?? throw new ArgumentNullException(nameof(layerRule));
    }

    /// <summary>Distance (mm) within which two arc centres count as the same.</summary>
    public double CenterToleranceMm { get; init; } = 2.0;

    /// <summary>Difference (mm) between the radius difference and the thickness that still makes a pair.</summary>
    public double ThicknessToleranceMm { get; init; } = 2.0;

    /// <summary>Pairs the arcs into curved walls.</summary>
    /// <param name="arcs">Arcs and circles read from the drawing (all layers; the wall layers are used).</param>
    /// <param name="unpaired">Messages about the wall-layer arcs left without a pair.</param>
    /// <exception cref="ArgumentNullException"><paramref name="arcs"/> is <c>null</c>.</exception>
    public IReadOnlyList<CurvedWall> Find(IReadOnlyList<DxfArcModel> arcs, out IReadOnlyList<string> unpaired)
    {
        ArgumentNullException.ThrowIfNull(arcs);

        var walls = new List<CurvedWall>();
        var messages = new List<string>();
        var wallArcs = arcs
            .Select(a => (Arc: a, Ok: _layerRule.TryGetThicknessMm(a.LayerName, out double t), Thickness: t))
            .Where(a => a.Ok)
            .ToList();
        var used = new HashSet<DxfArcModel>();

        foreach (var outer in wallArcs.OrderByDescending(a => a.Arc.Geometry.Radius))
        {
            if (used.Contains(outer.Arc))
                continue;

            Arc2D o = outer.Arc.Geometry;
            var best = wallArcs
                .Where(i => !used.Contains(i.Arc) && !ReferenceEquals(i.Arc, outer.Arc) &&
                            Math.Abs(i.Thickness - outer.Thickness) < 1e-6 &&
                            Distance(i.Arc.Geometry, o) <= CenterToleranceMm &&
                            Math.Abs(o.Radius - i.Arc.Geometry.Radius - outer.Thickness) <= ThicknessToleranceMm)
                .Select(i => (Inner: i, Overlap: o.Overlap(i.Arc.Geometry, 1e-3)))
                .Where(c => c.Overlap.Count > 0)
                .OrderByDescending(c => c.Overlap.Sum(a => a.SweepAngle))
                .FirstOrDefault();
            if (best.Overlap is null)
                continue;

            used.Add(outer.Arc);
            used.Add(best.Inner.Arc);
            double radius = (o.Radius + best.Inner.Arc.Geometry.Radius) / 2;
            foreach (Arc2D part in best.Overlap)
            {
                Arc2D center = new Arc2D(o.Center, radius, part.StartAngle, part.SweepAngle);
                if (center.IsFullCircle)
                {
                    walls.Add(new CurvedWall(center with { SweepAngle = Math.PI }, outer.Thickness, outer.Arc.LayerName));
                    walls.Add(new CurvedWall(center with { StartAngle = Arc2D.Normalize(center.StartAngle + Math.PI), SweepAngle = Math.PI },
                        outer.Thickness, outer.Arc.LayerName));
                }
                else
                {
                    walls.Add(new CurvedWall(center, outer.Thickness, outer.Arc.LayerName));
                }
            }
        }

        foreach (var arc in wallArcs.Where(a => !used.Contains(a.Arc)))
        {
            Arc2D g = arc.Arc.Geometry;
            messages.Add($"Arc {arc.Arc.Handle} on {arc.Arc.LayerName} (centre ({g.Center.X:F0}, {g.Center.Y:F0}), radius {g.Radius:F0}) " +
                         $"has no concentric arc {arc.Thickness:F0} mm from it on the same layer; it was ignored.");
        }

        unpaired = messages;
        return walls;
    }

    private static double Distance(Arc2D a, Arc2D b) => netDxf.Vector2.Distance(a.Center, b.Center);
}
