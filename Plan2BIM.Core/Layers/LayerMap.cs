namespace Plan2BIM.Core.Layers;

/// <summary>
/// The user's layer names read as Plan2BIM layers: an ordered list of <see cref="LayerMapRule"/>s,
/// the first matching rule wins.
/// </summary>
public sealed class LayerMap
{
    /// <summary>Creates the map.</summary>
    /// <param name="rules">Rules, in order.</param>
    /// <exception cref="ArgumentNullException"><paramref name="rules"/> is <c>null</c>.</exception>
    public LayerMap(IEnumerable<LayerMapRule> rules)
    {
        Rules = (rules ?? throw new ArgumentNullException(nameof(rules))).ToList();
    }

    /// <summary>The map without rules: every layer is read under its own name.</summary>
    public static LayerMap Empty { get; } = new(Array.Empty<LayerMapRule>());

    /// <summary>Rules, in order.</summary>
    public IReadOnlyList<LayerMapRule> Rules { get; }

    /// <summary>Reads a layer name with the first matching rule.</summary>
    /// <param name="layerName">Layer name of the drawing.</param>
    /// <param name="target">The Plan2BIM layer; <c>null</c> when no rule matches.</param>
    /// <param name="ruleIndex">Index of the matching rule; -1 when none.</param>
    /// <returns>Whether a rule matches.</returns>
    public bool TryMap(string? layerName, out string? target, out int ruleIndex)
    {
        for (ruleIndex = 0; ruleIndex < Rules.Count; ruleIndex++)
        {
            if (Rules[ruleIndex].TryMap(layerName, out target))
                return true;
        }

        target = null;
        ruleIndex = -1;
        return false;
    }

    /// <summary>
    /// The map with the user's choice for some layers of a drawing: one rule per chosen layer
    /// (its exact name), then the earlier rules that read none of these layers, kept for other
    /// drawings. A layer chosen as not read gets no rule, and an earlier rule cannot read it either.
    /// </summary>
    /// <param name="choices">Layer names and the Plan2BIM layer each is read as; <c>null</c> or blank when not read.</param>
    /// <returns>The new map; choices whose Plan2BIM layer is not valid are left out.</returns>
    public LayerMap WithChoices(IEnumerable<(string Layer, string? Target)> choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        List<(string Layer, string? Target)> list = choices.ToList();

        var rules = new List<LayerMapRule>();
        foreach ((string layer, string? target) in list)
        {
            if (!string.IsNullOrWhiteSpace(target) && LayerMapRule.TryCreate(layer, target, out LayerMapRule? rule, out _))
                rules.Add(rule!);
        }

        rules.AddRange(Rules.Where(r => !list.Any(c => r.TryMap(c.Layer, out _))));
        return new LayerMap(rules);
    }
}
