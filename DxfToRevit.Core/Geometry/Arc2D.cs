using netDxf;

namespace DxfToRevit.Core.Geometry;

/// <summary>
/// A circular arc in the plan, counter-clockwise from its start angle through its sweep; a full
/// circle has a sweep of 2π. Angles are in radians, the start in [0, 2π).
/// </summary>
/// <param name="Center">Centre in millimetres.</param>
/// <param name="Radius">Radius in millimetres.</param>
/// <param name="StartAngle">Start angle in radians, in [0, 2π).</param>
/// <param name="SweepAngle">Sweep in radians, in (0, 2π].</param>
public sealed record class Arc2D(Vector2 Center, double Radius, double StartAngle, double SweepAngle)
{
    /// <summary>A full turn: 2π.</summary>
    public const double FullTurn = 2 * Math.PI;

    /// <summary>An arc from a start to an end angle (radians, counter-clockwise), angles normalised.</summary>
    /// <param name="center">Centre.</param>
    /// <param name="radius">Radius.</param>
    /// <param name="startAngle">Start angle.</param>
    /// <param name="endAngle">End angle; equal to the start for a full circle.</param>
    public static Arc2D FromAngles(Vector2 center, double radius, double startAngle, double endAngle)
    {
        double start = Normalize(startAngle);
        double sweep = Normalize(endAngle - startAngle);
        return new Arc2D(center, radius, start, sweep < 1e-12 ? FullTurn : sweep);
    }

    /// <summary>Whether the arc is a full circle.</summary>
    public bool IsFullCircle => SweepAngle >= FullTurn - 1e-9;

    /// <summary>The point at an angle.</summary>
    /// <param name="angle">Angle in radians.</param>
    public Vector2 PointAt(double angle) => new(Center.X + Radius * Math.Cos(angle), Center.Y + Radius * Math.Sin(angle));

    /// <summary>The start point.</summary>
    public Vector2 Start => PointAt(StartAngle);

    /// <summary>The end point.</summary>
    public Vector2 End => PointAt(StartAngle + SweepAngle);

    /// <summary>The point half way along the arc.</summary>
    public Vector2 Mid => PointAt(StartAngle + SweepAngle / 2);

    /// <summary>The arc's length.</summary>
    public double Length => Radius * SweepAngle;

    /// <summary>The same arc at another radius (same centre and angles).</summary>
    /// <param name="radius">The new radius.</param>
    public Arc2D WithRadius(double radius) => this with { Radius = radius };

    /// <summary>
    /// The angular overlap with another arc's angles, as arcs at this radius; none when the angles
    /// do not overlap by more than <paramref name="minSweep"/>.
    /// </summary>
    /// <param name="other">The other arc (its radius is ignored).</param>
    /// <param name="minSweep">Smallest overlap kept, in radians.</param>
    public IReadOnlyList<Arc2D> Overlap(Arc2D other, double minSweep = 1e-6)
    {
        ArgumentNullException.ThrowIfNull(other);
        var result = new List<Arc2D>();
        if (IsFullCircle && other.IsFullCircle)
        {
            result.Add(this);
            return result;
        }

        if (IsFullCircle || other.IsFullCircle)
        {
            Arc2D part = IsFullCircle ? other : this;
            result.Add(new Arc2D(Center, Radius, part.StartAngle, part.SweepAngle));
            return result;
        }

        // Unwrap the other arc around this one's start and intersect the intervals (twice, for wrap-around).
        foreach (double shift in new[] { -FullTurn, 0, FullTurn })
        {
            double a0 = StartAngle, a1 = StartAngle + SweepAngle;
            double b0 = other.StartAngle + shift, b1 = b0 + other.SweepAngle;
            double s = Math.Max(a0, b0), e = Math.Min(a1, b1);
            if (e - s > minSweep)
                result.Add(new Arc2D(Center, Radius, Normalize(s), e - s));
        }

        return result;
    }

    /// <summary>An angle in [0, 2π).</summary>
    /// <param name="angle">Angle in radians.</param>
    public static double Normalize(double angle)
    {
        double a = angle % FullTurn;
        if (a < 0)
            a += FullTurn;
        return a >= FullTurn - 1e-12 ? 0 : a;
    }

    /// <summary>The arc as points every <paramref name="maxStep"/> radians or less, from its start to its end.</summary>
    /// <param name="maxStep">Largest angle between points.</param>
    public IReadOnlyList<Vector2> Points(double maxStep = Math.PI / 36)
    {
        int steps = Math.Max(1, (int)Math.Ceiling(SweepAngle / maxStep));
        return Enumerable.Range(0, steps + 1).Select(i => PointAt(StartAngle + SweepAngle * i / steps)).ToList();
    }
}
