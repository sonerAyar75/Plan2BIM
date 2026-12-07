using System.Text.RegularExpressions;

namespace Plan2BIM.Core.Layers;

/// <summary>
/// One rule of the layer map: a layer name of the user's drawing, read as a Plan2BIM layer.
/// </summary>
/// <remarks>
/// The pattern matches the whole layer name, ignoring case. <c>*</c> stands for any text and
/// <c>{n}</c> for a whole number, which the target may repeat: <c>A-WALL-{n}</c> → <c>WALL-{n}</c>
/// reads the layer "A-WALL-20" as "WALL-20", a 20 cm wall.
/// </remarks>
public sealed class LayerMapRule
{
    /// <summary>The number placeholder of patterns and targets.</summary>
    public const string NumberPlaceholder = "{n}";

    private readonly Regex _regex;

    private LayerMapRule(string pattern, string target, Regex regex)
    {
        Pattern = pattern;
        Target = target;
        _regex = regex;
    }

    /// <summary>Layer name pattern of the user's drawing, for example <c>A-WALL-{n}</c>.</summary>
    public string Pattern { get; }

    /// <summary>Plan2BIM layer the matching layers are read as, for example <c>WALL-{n}</c>.</summary>
    public string Target { get; }

    /// <summary>
    /// The target of a layer the user chose not to read (<c>-</c>): its entities are left out, and
    /// the layer is not reported as one to map.
    /// </summary>
    public const string NotReadTarget = "-";

    /// <summary>Whether the matching layers are deliberately not read.</summary>
    public bool IsNotRead => Target == NotReadTarget;

    /// <summary>Creates a rule, or says why it is not valid.</summary>
    /// <param name="pattern">Layer name pattern.</param>
    /// <param name="target">Plan2BIM layer.</param>
    /// <param name="rule">The rule; <c>null</c> when not valid.</param>
    /// <param name="error">Why the rule is not valid; <c>null</c> when it is.</param>
    public static bool TryCreate(string? pattern, string? target, out LayerMapRule? rule, out string? error)
    {
        rule = null;
        pattern = pattern?.Trim() ?? string.Empty;
        target = target?.Trim() ?? string.Empty;

        error = pattern.Length == 0 ? "The layer pattern is empty."
            : target.Length == 0 ? $"'{pattern}' has no Plan2BIM layer to be read as."
            : Count(pattern) > 1 ? $"'{pattern}' has more than one {NumberPlaceholder}."
            : Count(target) > 1 ? $"'{target}' has more than one {NumberPlaceholder}."
            : Count(target) == 1 && Count(pattern) == 0 ? $"'{target}' uses {NumberPlaceholder}, but '{pattern}' has none to take it from."
            : target.Contains('*') ? $"'{target}' cannot contain *: it is one layer name."
            : null;
        if (error is not null)
            return false;

        string expression = Regex.Escape(pattern)
            .Replace(Regex.Escape(NumberPlaceholder), @"(?<n>\d+)")
            .Replace(@"\*", ".*");
        rule = new LayerMapRule(pattern, target, new Regex($"^{expression}$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant));
        return true;
    }

    /// <summary>Creates a rule.</summary>
    /// <param name="pattern">Layer name pattern.</param>
    /// <param name="target">Plan2BIM layer.</param>
    /// <exception cref="ArgumentException">The rule is not valid (see <see cref="TryCreate"/>).</exception>
    public static LayerMapRule Create(string pattern, string target) =>
        TryCreate(pattern, target, out LayerMapRule? rule, out string? error) ? rule! : throw new ArgumentException(error);

    /// <summary>Reads a layer name with the rule.</summary>
    /// <param name="layerName">Layer name of the drawing.</param>
    /// <param name="target">The Plan2BIM layer; <c>null</c> when the rule does not match.</param>
    /// <returns>Whether the rule matches the layer.</returns>
    public bool TryMap(string? layerName, out string? target)
    {
        target = null;
        if (string.IsNullOrWhiteSpace(layerName))
            return false;

        Match match = _regex.Match(layerName.Trim());
        if (!match.Success)
            return false;

        target = match.Groups["n"].Success ? Target.Replace(NumberPlaceholder, match.Groups["n"].Value) : Target;
        return true;
    }

    /// <inheritdoc />
    public override string ToString() => $"{Pattern} -> {Target}";

    private static int Count(string text) =>
        (text.Length - text.Replace(NumberPlaceholder, string.Empty, StringComparison.Ordinal).Length) / NumberPlaceholder.Length;
}
