using Plan2BIM.Core.Pipeline;

namespace Plan2BIM.Core.Layers;

/// <summary>The number of entities on a layer of the drawing.</summary>
/// <param name="Layer">Layer name in the drawing.</param>
/// <param name="Count">Entities on it.</param>
public sealed record class LayerCount(string Layer, int Count);

/// <summary>
/// Tells which layers of a drawing the import reads, directly or through the layer map, and which
/// hold drawing nothing reads, so a missing layer rule is easy to see. Used by the settings page
/// while the rules are edited, and by the summary.
/// </summary>
public static class LayerReport
{
    /// <summary>The layers with entities that no reader reads, under their own name or through the map.</summary>
    /// <param name="contents">Entities per layer of the drawing (<see cref="CenterLinePipeline.Result.LayerContents"/>).</param>
    /// <param name="rules">Layer rules with the map.</param>
    /// <returns>The unread layers, by name.</returns>
    public static IReadOnlyList<LayerCount> Unread(IEnumerable<LayerCount> contents, LayerRules rules)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(rules);
        return contents.Where(c => c.Count > 0 && ReadAs(c.Layer, rules) is null).ToList();
    }

    /// <summary>The layers of the drawing each rule of the map reads (a layer counts for the first rule that matches).</summary>
    /// <param name="contents">Entities per layer of the drawing.</param>
    /// <param name="rules">Layer rules with the map.</param>
    /// <returns>For each rule, in order, the layers it reads.</returns>
    public static IReadOnlyList<IReadOnlyList<LayerCount>> ByRule(IEnumerable<LayerCount> contents, LayerRules rules)
    {
        ArgumentNullException.ThrowIfNull(contents);
        ArgumentNullException.ThrowIfNull(rules);

        var byRule = rules.Map.Rules.Select(_ => new List<LayerCount>()).ToList();
        foreach (LayerCount layer in contents)
        {
            if (!rules.IsRead(layer.Layer) && rules.Map.TryMap(layer.Layer, out _, out int index))
                byRule[index].Add(layer);
        }

        return byRule;
    }

    /// <summary>
    /// The Plan2BIM layer a layer of the drawing is read as: its own name when a reader reads it,
    /// the target of the first matching rule when that target is read, else <c>null</c>.
    /// </summary>
    /// <param name="layer">Layer name in the drawing.</param>
    /// <param name="rules">Layer rules with the map.</param>
    public static string? ReadAs(string layer, LayerRules rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        if (rules.IsRead(layer))
            return layer;
        return rules.Map.TryMap(layer, out string? target, out _) && rules.IsRead(target) ? target : null;
    }
}
