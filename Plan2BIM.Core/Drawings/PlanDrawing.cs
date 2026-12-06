using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Drawings;

/// <summary>
/// A drawing as Plan2BIM reads it: the layers and the model-space entities, in plan millimetres,
/// independent of the file format and of the library that read it.
/// </summary>
/// <remarks>
/// A drawing source (<see cref="IDrawingSource"/>) turns a file into this model; the readers of
/// walls, columns, openings and floors read only this model. The model is immutable: placing the
/// drawing, hiding layers or reading layers under other names gives a new drawing.
/// </remarks>
public sealed class PlanDrawing
{
    private static readonly IReadOnlyDictionary<string, int> NoneSkipped = new Dictionary<string, int>();

    /// <summary>Creates a drawing.</summary>
    /// <param name="entities">Model-space entities in drawing order.</param>
    /// <param name="layers">Layers of the drawing; none when <c>null</c>.</param>
    /// <param name="skippedEntities">Kinds of entities the source left out, with their counts; none when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="entities"/> is <c>null</c>.</exception>
    public PlanDrawing(
        IEnumerable<DrawingEntity> entities,
        IEnumerable<DrawingLayer>? layers = null,
        IReadOnlyDictionary<string, int>? skippedEntities = null)
    {
        ArgumentNullException.ThrowIfNull(entities);
        Entities = entities.ToList();
        Layers = (layers ?? Array.Empty<DrawingLayer>()).ToList();
        SkippedEntities = skippedEntities ?? NoneSkipped;
    }

    /// <summary>Model-space entities in drawing order.</summary>
    public IReadOnlyList<DrawingEntity> Entities { get; }

    /// <summary>Layers of the drawing.</summary>
    public IReadOnlyList<DrawingLayer> Layers { get; }

    /// <summary>
    /// Kinds of entities the source left out because no reader uses them (hatches, dimensions,
    /// ...), with their counts.
    /// </summary>
    public IReadOnlyDictionary<string, int> SkippedEntities { get; }

    /// <summary>The entities of one kind, in drawing order.</summary>
    /// <typeparam name="T">Entity kind.</typeparam>
    public IEnumerable<T> OfType<T>() where T : DrawingEntity => Entities.OfType<T>();

    /// <summary>The same drawing with other entities (layers and skipped counts kept).</summary>
    /// <param name="entities">The entities.</param>
    public PlanDrawing WithEntities(IEnumerable<DrawingEntity> entities) => new(entities, Layers, SkippedEntities);

    /// <summary>
    /// The drawing placed where it sits in the model (a linked drawing that was moved or rotated):
    /// every model-space entity moved; block definitions stay as they are.
    /// </summary>
    /// <param name="placement">Placement; the same drawing for <see cref="PlanTransform.Identity"/>.</param>
    /// <exception cref="ArgumentNullException"><paramref name="placement"/> is <c>null</c>.</exception>
    public PlanDrawing Place(PlanTransform placement)
    {
        ArgumentNullException.ThrowIfNull(placement);
        return placement.IsIdentity ? this : WithEntities(Entities.Select(e => e.Place(placement)));
    }

    /// <summary>
    /// The drawing without the entities on layers switched off or frozen: they are not shown in
    /// the CAD program either. Entities inside blocks keep their layers: a block reference on a
    /// visible layer is read whole.
    /// </summary>
    /// <param name="removed">How many entities were left out.</param>
    public PlanDrawing WithoutHiddenLayers(out int removed)
    {
        var hidden = new HashSet<string>(Layers.Where(l => l.IsHidden).Select(l => l.Name), StringComparer.OrdinalIgnoreCase);
        List<DrawingEntity> shown = Entities.Where(e => !hidden.Contains(e.Layer)).ToList();
        removed = Entities.Count - shown.Count;
        return removed == 0 ? this : WithEntities(shown);
    }
}
