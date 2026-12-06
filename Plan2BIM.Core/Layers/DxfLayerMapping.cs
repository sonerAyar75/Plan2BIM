using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Core.Layers;

/// <summary>A layer of the drawing read as a Plan2BIM layer, with the number of entities moved.</summary>
/// <param name="Source">Layer name in the drawing.</param>
/// <param name="Target">Plan2BIM layer it is read as.</param>
/// <param name="EntityCount">Entities moved to the target layer.</param>
/// <param name="RuleIndex">Index of the rule of the map that matched.</param>
public sealed record class LayerMapping(string Source, string Target, int EntityCount, int RuleIndex);

/// <summary>
/// Moves the entities of the user's layers to the Plan2BIM layers the layer map reads them as,
/// before the readers see the drawing.
/// </summary>
/// <remarks>
/// Like placing a linked drawing, this happens once on the loaded document, so the readers and
/// the import modules stay unchanged: they find "A-WALL-20" lines on "WALL-20". Layers a reader
/// already reads keep their name, and only model-space entities move; block definitions are left
/// as drawn.
/// </remarks>
public static class DxfLayerMapping
{
    /// <summary>Applies the map to the model-space entities of a document.</summary>
    /// <param name="document">Loaded drawing; changed in place.</param>
    /// <param name="map">Layer map.</param>
    /// <param name="isRead">Whether a layer is already read under its own name; such layers are not mapped.</param>
    /// <returns>The layers moved, by source name.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static IReadOnlyList<LayerMapping> Apply(DxfDocument document, LayerMap map, Func<string, bool> isRead)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(isRead);
        if (map.Rules.Count == 0)
            return Array.Empty<LayerMapping>();

        var targets = new Dictionary<string, (Layer Layer, string Target, int Rule)?>(StringComparer.OrdinalIgnoreCase);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (EntityObject entity in document.Entities.All.ToList())
        {
            string source = entity.Layer?.Name ?? string.Empty;
            if (!targets.TryGetValue(source, out var target))
            {
                target = !isRead(source) && map.TryMap(source, out string? name, out int rule) && !string.Equals(name, source, StringComparison.OrdinalIgnoreCase)
                    ? (LayerOf(document, name!), name!, rule)
                    : null;
                targets[source] = target;
            }

            if (target is not { } t)
                continue;

            entity.Layer = t.Layer;
            counts[source] = counts.GetValueOrDefault(source) + 1;
        }

        return counts
            .Select(c => new LayerMapping(c.Key, targets[c.Key]!.Value.Target, c.Value, targets[c.Key]!.Value.Rule))
            .OrderBy(m => m.Source, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>The layer of the document with this name, added when missing.</summary>
    private static Layer LayerOf(DxfDocument document, string name) =>
        document.Layers.Contains(name) ? document.Layers[name] : document.Layers.Add(new Layer(name));
}
