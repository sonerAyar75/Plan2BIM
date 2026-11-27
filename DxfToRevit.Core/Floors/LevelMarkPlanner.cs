namespace DxfToRevit.Core.Floors;

/// <summary>
/// Works out the storey datum and the level of an area from the level marks of a drawing.
/// </summary>
/// <remarks>
/// The datum is the finished floor of the storey: the level written most often (on the ground
/// floor usually <c>±0.00</c>, on an upper floor for example <c>+3.50</c>); of equally frequent
/// levels the one nearest to zero. An area's level offset is its mark less the datum, so a
/// <c>+3.80</c> on a <c>+3.50</c> storey raises the area by 30 cm. Levels are compared to the millimetre.
/// </remarks>
public static class LevelMarkPlanner
{
    /// <summary>The storey datum in millimetres; <c>null</c> without marks.</summary>
    /// <param name="marks">Level marks of the drawing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="marks"/> is <c>null</c>.</exception>
    public static double? Datum(IEnumerable<LevelMark> marks)
    {
        ArgumentNullException.ThrowIfNull(marks);
        return marks
            .GroupBy(m => Math.Round(m.ElevationMm))
            .OrderByDescending(g => g.Count())
            .ThenBy(g => Math.Abs(g.Key))
            .Select(g => (double?)g.Key)
            .FirstOrDefault();
    }

    /// <summary>The marks standing in an area.</summary>
    /// <param name="area">Outline of the area.</param>
    /// <param name="marks">Level marks of the drawing.</param>
    /// <param name="toleranceMm">Distance within which a mark on the outline counts as inside.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IReadOnlyList<LevelMark> MarksIn(FloorBoundary area, IEnumerable<LevelMark> marks, double toleranceMm = 1.0)
    {
        ArgumentNullException.ThrowIfNull(area);
        ArgumentNullException.ThrowIfNull(marks);
        return marks.Where(m => area.Contains(m.PositionMm, toleranceMm)).ToList();
    }

    /// <summary>
    /// The level offset of an area from the datum, in millimetres: 0 without marks, <c>null</c> when
    /// its marks give different levels.
    /// </summary>
    /// <param name="marks">The marks standing in the area (<see cref="MarksIn"/>).</param>
    /// <param name="datumMm">Storey datum (<see cref="Datum"/>).</param>
    /// <exception cref="ArgumentNullException"><paramref name="marks"/> is <c>null</c>.</exception>
    public static double? OffsetOf(IReadOnlyList<LevelMark> marks, double? datumMm)
    {
        ArgumentNullException.ThrowIfNull(marks);
        if (marks.Count == 0 || datumMm is null)
            return 0;

        List<double> levels = marks.Select(m => Math.Round(m.ElevationMm)).Distinct().ToList();
        return levels.Count == 1 ? levels[0] - datumMm.Value : null;
    }
}
