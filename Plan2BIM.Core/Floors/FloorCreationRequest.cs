namespace Plan2BIM.Core.Floors;

/// <summary>
/// Request to create one floor: a structural slab, or the screed and finish of a room as one
/// floor. The outline is in millimetres (world coordinates); the height is the offset of the top
/// of the floor from the storey level.
/// </summary>
public sealed class FloorCreationRequest
{
    /// <summary>Creates a floor request.</summary>
    /// <param name="id">Request identifier (the source id, for example <c>S001</c> or <c>F001</c>).</param>
    /// <param name="kind">Slab or finish.</param>
    /// <param name="boundary">Outline with holes.</param>
    /// <param name="type">Floor type the host must provide.</param>
    /// <param name="levelName">Storey level; <c>null</c> lets the host choose its default level.</param>
    /// <param name="topOffsetMm">Offset of the floor top from the level, in millimetres.</param>
    /// <param name="sourceLayer">Source drawing layer, kept for traceability.</param>
    /// <param name="sourceHandle">Source drawing handle, kept for traceability.</param>
    /// <exception cref="ArgumentException"><paramref name="id"/> is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="boundary"/> or <paramref name="type"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="topOffsetMm"/> is not finite.</exception>
    public FloorCreationRequest(
        string id,
        FloorLayerKind kind,
        FloorBoundary boundary,
        FloorTypeProperties type,
        string? levelName = null,
        double topOffsetMm = 0,
        string? sourceLayer = null,
        string? sourceHandle = null)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id cannot be empty.", nameof(id));
        if (!double.IsFinite(topOffsetMm))
            throw new ArgumentOutOfRangeException(nameof(topOffsetMm));

        Id = id;
        Kind = kind;
        Boundary = boundary ?? throw new ArgumentNullException(nameof(boundary));
        Type = type ?? throw new ArgumentNullException(nameof(type));
        LevelName = string.IsNullOrWhiteSpace(levelName) ? null : levelName;
        TopOffsetMm = topOffsetMm;
        SourceLayer = sourceLayer;
        SourceHandle = sourceHandle;
    }

    /// <summary>Request identifier.</summary>
    public string Id { get; }

    /// <summary>Slab or finish.</summary>
    public FloorLayerKind Kind { get; }

    /// <summary>Whether the floor is structural (slabs are, finishes are not).</summary>
    public bool IsStructural => Kind == FloorLayerKind.Slab;

    /// <summary>Outline with holes, in millimetres.</summary>
    public FloorBoundary Boundary { get; }

    /// <summary>Floor type the host must provide.</summary>
    public FloorTypeProperties Type { get; }

    /// <summary>Storey level; <c>null</c> for the host default.</summary>
    public string? LevelName { get; }

    /// <summary>Offset of the floor top from the level, in millimetres.</summary>
    public double TopOffsetMm { get; }

    /// <summary>Source drawing layer.</summary>
    public string? SourceLayer { get; }

    /// <summary>Source drawing handle.</summary>
    public string? SourceHandle { get; }

    /// <summary>
    /// Text for the floor's comments (Revit's <c>Comments</c>): the room a finish belongs to, for
    /// example <c>103 Bedroom</c>, so that takeoffs can be grouped by room; <c>null</c> for none.
    /// </summary>
    public string? Comment { get; init; }

    /// <summary>Cladding along the floor's outer edges (the side cladding of a raised floor); <c>null</c> for none.</summary>
    public FloorEdgeCladding? EdgeCladding { get; init; }

    /// <summary>Shape of a sloped floor (low points and creases); <c>null</c> for a flat floor.</summary>
    public FloorShape? Shape { get; init; }

    /// <summary>Slope of a floor sloping as a plane (a ramp); <c>null</c> for a level floor.</summary>
    public FloorSlopeArrow? Slope { get; init; }

    /// <summary>The same request with another comment.</summary>
    /// <param name="comment">The comment; <c>null</c> for none.</param>
    public FloorCreationRequest WithComment(string? comment) =>
        new(Id, Kind, Boundary, Type, LevelName, TopOffsetMm, SourceLayer, SourceHandle)
        {
            Comment = comment,
            EdgeCladding = EdgeCladding,
            Shape = Shape,
            Slope = Slope
        };
}
