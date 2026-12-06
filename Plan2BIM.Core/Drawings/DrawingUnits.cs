namespace Plan2BIM.Core.Drawings;

/// <summary>Sizes and names of the <see cref="DrawingUnit"/> values.</summary>
public static class DrawingUnits
{
    /// <summary>The units Plan2BIM can tell apart, smallest first.</summary>
    public static IReadOnlyList<DrawingUnit> Known { get; } = new[]
    {
        DrawingUnit.Millimetres, DrawingUnit.Centimetres, DrawingUnit.Decimetres,
        DrawingUnit.Metres, DrawingUnit.Inches, DrawingUnit.Feet
    };

    /// <summary>Millimetres in one drawing unit.</summary>
    /// <param name="unit">The unit.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="unit"/> is <see cref="DrawingUnit.Unknown"/> or undefined.</exception>
    public static double Millimetres(DrawingUnit unit) => unit switch
    {
        DrawingUnit.Millimetres => 1.0,
        DrawingUnit.Centimetres => 10.0,
        DrawingUnit.Decimetres => 100.0,
        DrawingUnit.Metres => 1000.0,
        DrawingUnit.Inches => 25.4,
        DrawingUnit.Feet => 304.8,
        _ => throw new ArgumentOutOfRangeException(nameof(unit), unit, "The unit has no size.")
    };

    /// <summary>The unit's name for messages, in lower case and plural (<c>centimetres</c>).</summary>
    /// <param name="unit">The unit.</param>
    public static string Name(DrawingUnit unit) => unit switch
    {
        DrawingUnit.Millimetres => "millimetres",
        DrawingUnit.Centimetres => "centimetres",
        DrawingUnit.Decimetres => "decimetres",
        DrawingUnit.Metres => "metres",
        DrawingUnit.Inches => "inches",
        DrawingUnit.Feet => "feet",
        _ => "not given"
    };

    /// <summary>
    /// The unit of a name as Revit or a user writes it: <c>Millimeter</c>, <c>centimetres</c>,
    /// <c>cm</c>, <c>Meters</c>, <c>Feet</c>, ...; <see cref="DrawingUnit.Unknown"/> for anything else.
    /// </summary>
    /// <param name="name">The name; may be <c>null</c>.</param>
    public static DrawingUnit Parse(string? name)
    {
        string text = (name ?? string.Empty).Trim().ToLowerInvariant();
        if (text.Length == 0)
            return DrawingUnit.Unknown;
        if (text is "mm" || text.StartsWith("millimet", StringComparison.Ordinal))
            return DrawingUnit.Millimetres;
        if (text is "cm" || text.StartsWith("centimet", StringComparison.Ordinal))
            return DrawingUnit.Centimetres;
        if (text is "dm" || text.StartsWith("decimet", StringComparison.Ordinal))
            return DrawingUnit.Decimetres;
        if (text is "m" || text.StartsWith("meter", StringComparison.Ordinal) || text.StartsWith("metre", StringComparison.Ordinal))
            return DrawingUnit.Metres;
        if (text is "in" || text.StartsWith("inch", StringComparison.Ordinal))
            return DrawingUnit.Inches;
        if (text is "ft" or "foot" || text.StartsWith("feet", StringComparison.Ordinal))
            return DrawingUnit.Feet;
        return DrawingUnit.Unknown;
    }
}
