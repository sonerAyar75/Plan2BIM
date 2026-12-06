namespace Plan2BIM.Core.Floors;

/// <summary>
/// A floor finish read from a <c>FLOOR-FINISH-&lt;code&gt;-&lt;cm&gt;</c> layer. In Revit it becomes
/// one floor of screed and finish; the screed thickness comes from the storey build-up
/// (<see cref="FloorBuildUp"/>).
/// </summary>
public sealed class FloorFinishModel
{
    /// <summary>Creates a finish.</summary>
    /// <param name="id">Identifier (for example <c>F001</c>).</param>
    /// <param name="sourceLayer">Source layer name.</param>
    /// <param name="handle">Drawing handle of the outer outline.</param>
    /// <param name="boundary">Outline with holes.</param>
    /// <param name="code">Finish code (for example <c>CARPET</c>).</param>
    /// <param name="finishThicknessMm">Finish thickness without the screed, in millimetres.</param>
    /// <exception cref="ArgumentException">A text value is empty.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="boundary"/> is <c>null</c>.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="finishThicknessMm"/> is not positive.</exception>
    public FloorFinishModel(
        string id,
        string sourceLayer,
        string handle,
        FloorBoundary boundary,
        string code,
        double finishThicknessMm)
    {
        if (string.IsNullOrWhiteSpace(id))
            throw new ArgumentException("Id cannot be empty.", nameof(id));
        if (string.IsNullOrWhiteSpace(sourceLayer))
            throw new ArgumentException("Source layer cannot be empty.", nameof(sourceLayer));
        if (string.IsNullOrWhiteSpace(handle))
            throw new ArgumentException("Handle cannot be empty.", nameof(handle));
        if (string.IsNullOrWhiteSpace(code))
            throw new ArgumentException("Code cannot be empty.", nameof(code));
        if (finishThicknessMm <= 0)
            throw new ArgumentOutOfRangeException(nameof(finishThicknessMm));

        Id = id;
        SourceLayer = sourceLayer;
        Handle = handle;
        Boundary = boundary ?? throw new ArgumentNullException(nameof(boundary));
        Code = code;
        FinishThicknessMm = finishThicknessMm;
    }

    /// <summary>Identifier.</summary>
    public string Id { get; }

    /// <summary>Source layer name.</summary>
    public string SourceLayer { get; }

    /// <summary>Drawing handle of the outer outline.</summary>
    public string Handle { get; }

    /// <summary>Outline with holes.</summary>
    public FloorBoundary Boundary { get; }

    /// <summary>Finish code.</summary>
    public string Code { get; }

    /// <summary>Finish thickness without the screed, in millimetres.</summary>
    public double FinishThicknessMm { get; }

    /// <summary>
    /// For a zone (<see cref="FloorZonePlanner"/>): the text of its label, for example "Border";
    /// <c>null</c> for a finish drawn as an outline on its finish layer.
    /// </summary>
    public string? ZoneName { get; init; }

    /// <summary>Whether the finish is a zone of a room rather than an outline drawn on a finish layer.</summary>
    public bool IsZone => ZoneName is not null;

    /// <summary>The text of the label standing in a drawn finish of the same finish, which names it (its comment); <c>null</c> without one.</summary>
    public string? Name { get; init; }
}
