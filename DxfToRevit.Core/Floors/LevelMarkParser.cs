using System.Globalization;
using System.Text.RegularExpressions;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Reads a level as drawings write it, in metres: <c>±0.00</c>, <c>+0.30</c>, <c>-0.30</c>,
/// <c>0.50</c>. The plus-minus sign may be written <c>±</c>, <c>+-</c>, <c>+/-</c> or with the
/// AutoCAD code <c>%%p</c>, and only before zero (<c>±0.02</c> is not a level: it says neither
/// up nor down); a comma may stand for the decimal point.
/// </summary>
public static class LevelMarkParser
{
    private static readonly Regex Level = new(
        @"^(?<sign>±|\+/-|\+-|%%p|\+|-)?(?<value>\d+(?:[.,]\d+)?)$",
        RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled);

    /// <summary>Reads a level in metres and returns millimetres.</summary>
    /// <param name="text">The text of the mark; spaces are ignored.</param>
    /// <param name="mm">The level in millimetres.</param>
    /// <returns><c>true</c> when the text is a level.</returns>
    public static bool TryParse(string? text, out double mm)
    {
        mm = 0;
        if (string.IsNullOrWhiteSpace(text))
            return false;

        Match match = Level.Match(text.Replace(" ", string.Empty).Trim());
        if (!match.Success ||
            !double.TryParse(match.Groups["value"].Value.Replace(',', '.'), NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture, out double metres))
            return false;

        string sign = match.Groups["sign"].Value;
        // A plus-minus sign is only written before zero: ±0.02 does not say up or down.
        if (sign.Length > 1 || sign == "±")
        {
            if (metres != 0)
                return false;
        }

        mm = (sign == "-" ? -metres : metres) * 1000.0;
        return true;
    }

    /// <summary>A level in metres with a sign, as drawings write it: <c>±0.00</c>, <c>+0.30</c>, <c>-0.30</c>.</summary>
    /// <param name="mm">Level in millimetres.</param>
    public static string Format(double mm)
    {
        double m = Math.Round(mm) / 1000.0;
        return Math.Abs(m) < 0.0005
            ? "±0.00"
            : (m > 0 ? "+" : "-") + Math.Abs(m).ToString("0.00", CultureInfo.InvariantCulture);
    }
}
