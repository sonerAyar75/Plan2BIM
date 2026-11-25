using System.Globalization;
using System.Text.RegularExpressions;

namespace DxfToRevit.Core.Floors;

/// <summary>
/// Floor layer naming rule. A floor layer is a base name (default <c>FLOOR</c>) followed by
/// <c>-</c> and a suffix:
/// <list type="bullet">
/// <item><c>FLOOR-STRUCTURAL-15</c>: a structural slab, 15 cm thick;</item>
/// <item><c>FLOOR-FINISH-CARPET-2</c>: a floor finish with the code <c>CARPET</c>, 2 cm thick
/// (the finish only; the screed below it is worked out from the storey build-up).</item>
/// </list>
/// The last part is the thickness in centimetres (decimals with <c>.</c> or <c>,</c>); everything
/// between the finish keyword and the thickness is the code, hyphens included. Matching is
/// case-insensitive and ignores surrounding whitespace; codes are returned in upper case.
/// </summary>
/// <remarks>
/// The names and keywords are data, so an office standard with other layer names only needs
/// another rule, not a code change.
/// </remarks>
public sealed class FloorLayerRule
{
    private readonly string[] _names;
    private readonly Regex _slabRegex;
    private readonly Regex _finishRegex;

    /// <summary>Creates the rule.</summary>
    /// <param name="baseNames">Base layer names; <c>FLOOR</c> when <c>null</c>.</param>
    /// <param name="structuralKeyword">Keyword of slab layers; <c>STRUCTURAL</c> when <c>null</c>.</param>
    /// <param name="finishKeyword">Keyword of finish layers; <c>FINISH</c> when <c>null</c>.</param>
    /// <exception cref="ArgumentException">No base name is given, or a name or keyword is blank, or both keywords are equal.</exception>
    public FloorLayerRule(
        IEnumerable<string>? baseNames = null,
        string? structuralKeyword = null,
        string? finishKeyword = null)
    {
        _names = (baseNames ?? new[] { "FLOOR" }).Select(n => n?.Trim() ?? string.Empty).ToArray();
        if (_names.Length == 0 || _names.Any(n => n.Length == 0))
            throw new ArgumentException("At least one non-blank floor layer name is required.", nameof(baseNames));

        StructuralKeyword = (structuralKeyword ?? "STRUCTURAL").Trim();
        FinishKeyword = (finishKeyword ?? "FINISH").Trim();
        if (StructuralKeyword.Length == 0 || FinishKeyword.Length == 0)
            throw new ArgumentException("Floor layer keywords cannot be blank.");
        if (StructuralKeyword.Equals(FinishKeyword, StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("The structural and finish keywords must differ.");

        string bases = string.Join("|", _names.Select(Regex.Escape));
        const string thickness = @"(\d+(?:[.,]\d+)?)";
        const RegexOptions options = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant | RegexOptions.Compiled;
        _slabRegex = new Regex($@"^\s*(?:{bases})-{Regex.Escape(StructuralKeyword)}-{thickness}\s*$", options);
        _finishRegex = new Regex($@"^\s*(?:{bases})-{Regex.Escape(FinishKeyword)}-(.+?)-{thickness}\s*$", options);
    }

    /// <summary>The base layer names.</summary>
    public IReadOnlyList<string> BaseNames => _names;

    /// <summary>Keyword of slab layers.</summary>
    public string StructuralKeyword { get; }

    /// <summary>Keyword of finish layers.</summary>
    public string FinishKeyword { get; }

    /// <summary>
    /// Whether the layer belongs to floors (a base name, or a base name with a <c>-</c> suffix),
    /// whether or not the rest of the name can be read.
    /// </summary>
    /// <param name="layerName">Layer name.</param>
    public bool IsFloorLayer(string? layerName)
    {
        if (string.IsNullOrWhiteSpace(layerName))
            return false;

        string name = layerName.Trim();
        return _names.Any(n =>
            name.Equals(n, StringComparison.OrdinalIgnoreCase) ||
            name.StartsWith(n + "-", StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Reads a slab or finish layer name.</summary>
    /// <param name="layerName">Layer name.</param>
    /// <param name="floorLayer">What the layer holds; <c>null</c> when it cannot be read.</param>
    /// <returns><c>true</c> for a slab or finish layer with a positive thickness.</returns>
    public bool TryParse(string? layerName, out FloorLayerName? floorLayer)
    {
        floorLayer = null;
        if (string.IsNullOrWhiteSpace(layerName))
            return false;

        Match slab = _slabRegex.Match(layerName);
        if (slab.Success)
        {
            if (!TryReadCentimetres(slab.Groups[1].Value, out double mm))
                return false;
            floorLayer = new FloorLayerName(FloorLayerKind.Slab, null, mm);
            return true;
        }

        Match finish = _finishRegex.Match(layerName);
        if (finish.Success)
        {
            string code = finish.Groups[1].Value.Trim();
            if (code.Length == 0 || !TryReadCentimetres(finish.Groups[2].Value, out double mm))
                return false;
            floorLayer = new FloorLayerName(FloorLayerKind.Finish, code.ToUpperInvariant(), mm);
            return true;
        }

        return false;
    }

    /// <summary>Reads a positive number of centimetres and returns millimetres.</summary>
    private static bool TryReadCentimetres(string text, out double mm)
    {
        mm = 0;
        if (!double.TryParse(
                text.Replace(',', '.'),
                NumberStyles.AllowDecimalPoint,
                CultureInfo.InvariantCulture,
                out double cm))
        {
            return false;
        }

        mm = cm * 10.0;
        return mm > 0;
    }
}
