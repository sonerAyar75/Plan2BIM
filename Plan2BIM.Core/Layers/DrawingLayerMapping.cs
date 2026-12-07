using Plan2BIM.Core.Drawings;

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
/// Like placing a linked drawing, this happens once on the drawing, so the readers and the import
/// modules stay unchanged: they find "A-WALL-20" lines on "WALL-20". Layers a reader already reads
/// keep their name, and only model-space entities move; block definitions are left as drawn.
/// </remarks>
public static class DrawingLayerMapping
{
    /// <summary>Applies the map to the model-space entities of a drawing.</summary>
    /// <param name="drawing">The drawing.</param>
    /// <param name="map">Layer map.</param>
    /// <param name="isRead">Whether a layer is already read under its own name; such layers are not mapped.</param>
    /// <param name="mappings">The layers moved, by source name.</param>
    /// <returns>The drawing with the entities on their target layers.</returns>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static PlanDrawing Apply(PlanDrawing drawing, LayerMap map, Func<string, bool> isRead, out IReadOnlyList<LayerMapping> mappings)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(isRead);
        mappings = Array.Empty<LayerMapping>();
        if (map.Rules.Count == 0)
            return drawing;

        var targets = new Dictionary<string, (string Target, int Rule)?>(StringComparer.OrdinalIgnoreCase);
        var counts = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var entities = new List<DrawingEntity>(drawing.Entities.Count);
        foreach (DrawingEntity entity in drawing.Entities)
        {
            string source = entity.Layer;
            if (!targets.TryGetValue(source, out var target))
            {
                target = !isRead(source) && map.TryMap(source, out string? name, out int rule) && name != LayerMapRule.NotReadTarget &&
                         !string.Equals(name, source, StringComparison.OrdinalIgnoreCase)
                    ? (name!, rule)
                    : null;
                targets[source] = target;
            }

            if (target is not { } t)
            {
                entities.Add(entity);
                continue;
            }

            entities.Add(entity with { Layer = t.Target });
            counts[source] = counts.GetValueOrDefault(source) + 1;
        }

        if (counts.Count == 0)
            return drawing;

        mappings = counts
            .Select(c => new LayerMapping(c.Key, targets[c.Key]!.Value.Target, c.Value, targets[c.Key]!.Value.Rule))
            .OrderBy(m => m.Source, StringComparer.OrdinalIgnoreCase)
            .ToList();
        IEnumerable<DrawingLayer> added = mappings
            .Select(m => m.Target)
            .Where(name => !drawing.Layers.Any(l => string.Equals(l.Name, name, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Select(name => new DrawingLayer(name));
        return new PlanDrawing(entities, drawing.Layers.Concat(added), drawing.SkippedEntities, drawing.Unit);
    }
}
