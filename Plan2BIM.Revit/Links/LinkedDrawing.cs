using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Revit.Links;

/// <summary>
/// A DWG or DXF linked into the project, as the import sees it: which file, on which level, where
/// it is placed, and whether it can be imported.
/// </summary>
public sealed class LinkedDrawing
{
    /// <summary>Creates the description of a link.</summary>
    /// <param name="instanceId">Element id of the link instance.</param>
    /// <param name="name">Name of the link (its file name).</param>
    /// <param name="path">Full path of the linked file; <c>null</c> when Revit has none (an imported, not linked, drawing).</param>
    /// <param name="levelName">Level the link sits on; <c>null</c> when unknown.</param>
    /// <param name="placement">Where the drawing is placed; <c>null</c> when it cannot be placed.</param>
    /// <param name="problem">Why it cannot be imported; <c>null</c> when it can.</param>
    /// <param name="notes">Things to check that do not stop the import (for example the link's units).</param>
    public LinkedDrawing(
        long instanceId,
        string name,
        string? path,
        string? levelName,
        PlanTransform? placement,
        string? problem,
        IReadOnlyList<string>? notes = null)
    {
        InstanceId = instanceId;
        Name = name ?? throw new ArgumentNullException(nameof(name));
        Path = path;
        LevelName = levelName;
        Placement = placement;
        Problem = problem ?? (placement is null ? "The link cannot be placed." : null);
        Notes = notes ?? Array.Empty<string>();
    }

    /// <summary>Element id of the link instance.</summary>
    public long InstanceId { get; }

    /// <summary>Name of the link (its file name).</summary>
    public string Name { get; }

    /// <summary>Full path of the linked file; <c>null</c> when there is none.</summary>
    public string? Path { get; }

    /// <summary>Level the link sits on; <c>null</c> when unknown.</summary>
    public string? LevelName { get; }

    /// <summary>Where the drawing is placed in the model; <c>null</c> when it cannot be placed.</summary>
    public PlanTransform? Placement { get; }

    /// <summary>Why the link cannot be imported; <c>null</c> when it can.</summary>
    public string? Problem { get; }

    /// <summary>Things to check that do not stop the import.</summary>
    public IReadOnlyList<string> Notes { get; }

    /// <summary>
    /// The link type's "Import Units" as Revit shows it (for example "Centimeter"); <c>null</c> when
    /// unknown. Checked against the unit the drawing is read in (<see cref="LinkedDrawingUnits.Mismatch"/>).
    /// </summary>
    public string? ImportUnits { get; init; }

    /// <summary>Whether the link can be imported.</summary>
    public bool CanImport => Problem is null && Placement is not null && Path is not null;

    /// <summary>Short description of the placement for lists: "origin" or the turn and move.</summary>
    public string PlacementText =>
        Placement is null ? "-"
        : Placement.IsIdentity ? "origin"
        : Math.Abs(Placement.AngleRadians) < 1e-9 ? "moved"
        : $"moved, {Placement.AngleRadians * 180 / Math.PI:0.#}°";
}
