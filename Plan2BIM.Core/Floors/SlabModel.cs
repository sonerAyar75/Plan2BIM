namespace Plan2BIM.Core.Floors;

/// <summary>
/// A structural slab read from a <c>FLOOR-STRUCTURAL-&lt;cm&gt;</c> layer.
/// </summary>
public sealed class SlabModel
{
    /// <summary>Creates a slab.</summary>
    /// <param name="id">Identifier (for example <c>S001</c>).</param>
    /// <param name="sourceLayer">Source layer name.</param>
    /// <param name="handle">Drawing handle of the outer outline.</param>
    /// <param name="boundary">Outline with holes.</param>
    /// <param name="thicknessMm">Slab thickness in millimetres.</param>
    /// <exception cref="ArgumentException">A text value is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="boundary"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="thicknessMm"/> is not positive.</exception>
    public SlabModel(string id, string sourceLayer, string handle, FloorBoundary boundary, double thicknessMm)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(sourceLayer))
            throw new ArgumentException("Source layer cannot be empty.", nameof(sourceLayer));
        if (string.IsNullOrWhiteSpace(handle))
            throw new ArgumentException("Handle cannot be empty.", nameof(handle));
        if (thicknessMm <= 0)
            throw new ArgumentOutOfRangeException(nameof(thicknessMm));

        Id = id;
        SourceLayer = sourceLayer;
        Handle = handle;
        Boundary = boundary ?? throw new ArgumentNullException(nameof(boundary));
        ThicknessMm = thicknessMm;
    }

    /// <summary>Identifier.</summary>
    public string Id { get; }

    /// <summary>Source layer name.</summary>
    public string SourceLayer { get; }

    /// <summary>Drawing handle of the outer outline.</summary>
    public string Handle { get; }

    /// <summary>Outline with holes.</summary>
    public FloorBoundary Boundary { get; }

    /// <summary>Slab thickness in millimetres.</summary>
    public double ThicknessMm { get; }

    /// <summary>Drawing handles of the hole outlines, in the order of <see cref="FloorBoundary.Holes"/>; empty when unknown.</summary>
    public IReadOnlyList<string> HoleHandles { get; init; } = Array.Empty<string>();

    /// <summary>
    /// Offset of the slab top from the level, in millimetres: 0 for a slab of the storey, the drop
    /// (negative) or rise of a slab step (<see cref="SlabStepPlanner"/>).
    /// </summary>
    public double TopOffsetMm { get; init; }
}
