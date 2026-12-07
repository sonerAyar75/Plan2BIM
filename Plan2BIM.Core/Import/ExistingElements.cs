namespace Plan2BIM.Core.Import;

/// <summary>Snapshot of the walls, columns, openings and floors of a model, read before an import.</summary>
public sealed class ExistingElements
{
    /// <summary>A model without elements.</summary>
    public static ExistingElements Empty { get; } = new(
        Array.Empty<ExistingWall>(), Array.Empty<ExistingColumn>(), Array.Empty<ExistingOpening>());

    /// <summary>Straight and curved walls.</summary>
    public IReadOnlyList<ExistingWall> Walls { get; }

    /// <summary>Columns.</summary>
    public IReadOnlyList<ExistingColumn> Columns { get; }

    /// <summary>Doors, windows and wall openings.</summary>
    public IReadOnlyList<ExistingOpening> Openings { get; }

    /// <summary>Floors (slabs and finishes).</summary>
    public IReadOnlyList<ExistingFloor> Floors { get; }

    /// <summary>Creates the snapshot.</summary>
    /// <param name="walls">Straight and curved walls.</param>
    /// <param name="columns">Columns.</param>
    /// <param name="openings">Doors, windows and wall openings.</param>
    /// <param name="floors">Floors; none when <c>null</c>.</param>
    /// <exception cref="ArgumentNullException">A wall, column or opening list is <c>null</c>.</exception>
    public ExistingElements(
        IReadOnlyList<ExistingWall> walls,
        IReadOnlyList<ExistingColumn> columns,
        IReadOnlyList<ExistingOpening> openings,
        IReadOnlyList<ExistingFloor>? floors = null)
    {
        Walls = walls ?? throw new ArgumentNullException(nameof(walls));
        Columns = columns ?? throw new ArgumentNullException(nameof(columns));
        Openings = openings ?? throw new ArgumentNullException(nameof(openings));
        Floors = floors ?? Array.Empty<ExistingFloor>();
    }
}
