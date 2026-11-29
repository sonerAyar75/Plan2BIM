using System.Globalization;

namespace DxfToRevit.Revit.Floors;

/// <summary>
/// Numbers the rooms the import places by storey, as architectural drawings do: 101, 102, ... on the
/// first storey, 201, ... on the second, B101, ... on the first basement. Rooms already in the
/// project keep their numbers; a number in use is skipped.
/// </summary>
/// <remarks>
/// The storey of a level is its place among the levels by elevation: the lowest level at or above
/// zero is storey 1, the next one 2; below zero the levels are basements B1, B2, ... downwards.
/// The rooms are numbered in reading order: by rows from the top of the plan down (a room within
/// <see cref="RowMm"/> below the top room of a row joins it), each row from left to right.
/// </remarks>
public static class StoreyRoomNumbering
{
    /// <summary>Height of a row of rooms in the reading order, in millimetres.</summary>
    public const double RowMm = 1000.0;

    /// <summary>The storey prefix of a level: <c>1</c>, <c>2</c>, ... from the lowest level at or above zero; <c>B1</c>, ... below.</summary>
    /// <param name="levelElevations">Elevations of all levels of the project, in any unit.</param>
    /// <param name="elevation">Elevation of the level, in the same unit.</param>
    /// <exception cref="System.ArgumentNullException"><paramref name="levelElevations"/> is <c>null</c>.</exception>
    public static string StoreyPrefix(IEnumerable<double> levelElevations, double elevation)
    {
        ArgumentNullException.ThrowIfNull(levelElevations);
        const double tolerance = 1e-6;
        List<double> levels = levelElevations.Append(elevation).Distinct().ToList();
        if (elevation >= -tolerance)
            return (levels.Count(e => e >= -tolerance && e < elevation - tolerance) + 1).ToString(CultureInfo.InvariantCulture);
        return "B" + (levels.Count(e => e < -tolerance && e > elevation + tolerance) + 1).ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// The numbers of new rooms in reading order: the prefix and a two-digit sequence (<c>101</c>,
    /// <c>102</c>, ...), skipping the numbers already used.
    /// </summary>
    /// <param name="prefix">Storey prefix (<see cref="StoreyPrefix"/>).</param>
    /// <param name="positionsMm">Positions of the new rooms (x, y) in millimetres.</param>
    /// <param name="used">Room numbers already used in the project.</param>
    /// <returns>A number for each position, in the order of <paramref name="positionsMm"/>.</returns>
    /// <exception cref="System.ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IReadOnlyList<string> Numbers(string prefix, IReadOnlyList<(double X, double Y)> positionsMm, IEnumerable<string> used)
    {
        ArgumentNullException.ThrowIfNull(prefix);
        ArgumentNullException.ThrowIfNull(positionsMm);
        ArgumentNullException.ThrowIfNull(used);

        var taken = new HashSet<string>(used.Where(u => !string.IsNullOrWhiteSpace(u)).Select(u => u.Trim()), StringComparer.OrdinalIgnoreCase);
        var numbers = new string[positionsMm.Count];
        int next = 1;
        // Rows from the top down: a room within RowMm below the row's top room joins that row.
        var order = new List<int>();
        List<int> byHeight = Enumerable.Range(0, positionsMm.Count).OrderByDescending(i => positionsMm[i].Y).ToList();
        for (int start = 0; start < byHeight.Count;)
        {
            double top = positionsMm[byHeight[start]].Y;
            int end = start;
            while (end < byHeight.Count && positionsMm[byHeight[end]].Y >= top - RowMm)
                end++;
            order.AddRange(byHeight.GetRange(start, end - start).OrderBy(i => positionsMm[i].X));
            start = end;
        }

        foreach (int index in order)
        {
            string number;
            do
            {
                number = prefix + next.ToString("00", CultureInfo.InvariantCulture);
                next++;
            }
            while (!taken.Add(number));

            numbers[index] = number;
        }

        return numbers;
    }
}
