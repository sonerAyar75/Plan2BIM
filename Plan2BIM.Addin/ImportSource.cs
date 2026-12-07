using Plan2BIM.Core.Geometry;
using Plan2BIM.Revit.Links;

namespace Plan2BIM.Addin;

/// <summary>Where the drawing of an import comes from: a drawing linked in the project, or a file on disk.</summary>
/// <param name="Path">The drawing file.</param>
/// <param name="Placement">Where the drawing is placed in the model: the link's place, or the project origin for a file.</param>
/// <param name="Link">The linked drawing; <c>null</c> for a file on disk.</param>
internal sealed record class ImportSource(string Path, PlanTransform Placement, LinkedDrawing? Link)
{
    /// <summary>A linked drawing that can be imported (<see cref="LinkedDrawing.CanImport"/>).</summary>
    /// <param name="link">The link.</param>
    public static ImportSource FromLink(LinkedDrawing link) => new(link.Path!, link.Placement!, link);

    /// <summary>A file on disk, placed at the project origin.</summary>
    /// <param name="path">The drawing file.</param>
    public static ImportSource FromFile(string path) => new(path, PlanTransform.Identity, null);

    /// <summary>The line of the drawing list, for example <c>Linked: Kat1.dwg — Level 1, moved</c>.</summary>
    public string Text => Link is null
        ? $"File: {System.IO.Path.GetFileName(Path)} (at the project origin)"
        : $"Linked: {Link.Name} — {Link.LevelName ?? "no level"}, {Link.PlacementText}";

    /// <summary>Whether two sources are the same link, or the same file.</summary>
    /// <param name="other">Other source.</param>
    public bool IsSame(ImportSource other) =>
        Link is not null
            ? other.Link?.InstanceId == Link.InstanceId
            : other.Link is null && string.Equals(Path, other.Path, StringComparison.OrdinalIgnoreCase);

    /// <inheritdoc />
    public override string ToString() => Text;
}

/// <summary>The drawing of an import and the others it can be switched to in the import dialog.</summary>
/// <param name="Current">The drawing being imported.</param>
/// <param name="Links">The linked drawings of the project that can be imported.</param>
internal sealed record class ImportSourceChoice(ImportSource Current, IReadOnlyList<ImportSource> Links);
