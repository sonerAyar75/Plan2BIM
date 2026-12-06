using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Openings;

/// <summary>
/// Reads opening marker blocks (doors, windows, empty openings) from the model space.
/// </summary>
/// <remarks>
/// A block reference is a marker when its block name — for a stretched dynamic block the name of
/// the dynamic block, which the drawing source resolves — or its layer matches an
/// <see cref="OpeningDefinition"/>. The marker geometry is the first closed 4-vertex polyline of
/// the block, transformed to world coordinates with the reference's position, rotation, scale and
/// mirroring (<see cref="DrawingBlockReference.ToWorld"/>), so the width of a stretched dynamic block
/// is read from its actual geometry. The visible circles of the block are hinge marks; circles hidden
/// by a visibility state are ignored, so a block may switch the circle position with named
/// visibility states. <see cref="OpeningInterpreter"/> derives the swing side and hinge end from the circle.
/// </remarks>
public sealed class OpeningReader
{
    private readonly OpeningDefinitionRegistry _registry;

    /// <summary>Creates the reader.</summary>
    /// <param name="registry">Recognised opening kinds; the default kinds are used when <c>null</c>.</param>
    public OpeningReader(OpeningDefinitionRegistry? registry = null)
    {
        _registry = registry ?? OpeningDefinitionRegistry.CreateDefault();
    }

    /// <summary>The recognised opening kinds.</summary>
    public OpeningDefinitionRegistry Registry => _registry;

    /// <summary>Reads every opening marker of the drawing.</summary>
    /// <param name="drawing">The drawing.</param>
    /// <returns>The markers and the issues of markers that could not be read.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public OpeningReadResult ReadMarkers(PlanDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);

        var markers = new List<OpeningMarker>();
        var issues = new List<OpeningIssue>();

        foreach (DrawingBlockReference insert in drawing.OfType<DrawingBlockReference>())
        {
            if (insert.Block is null)
                continue;

            string blockName = insert.BlockName;
            OpeningDefinition? definition = _registry.Find(blockName, insert.Layer);
            if (definition is null)
                continue;

            if (insert.Facing != PlanFacing.Up)
            {
                issues.Add(OpeningIssue.Error(OpeningIssueCode.InvalidMarker, insert.Handle, insert.Position,
                    $"{definition.Name}: the block reference is not in the XY plane (extrusion direction is not +Z)."));
                continue;
            }

            if (!TryFindRectangle(insert.Block.Entities, out List<Vector2> localRectangle))
            {
                issues.Add(OpeningIssue.Error(OpeningIssueCode.InvalidMarker, insert.Handle, insert.Position,
                    $"{definition.Name}: block '{blockName}' has no closed 4-vertex rectangle."));
                continue;
            }

            // Circles hidden by the current visibility state of a dynamic block are not visible,
            // also for the default state.
            List<Vector2> hingePoints = insert.Block.Entities.OfType<DrawingCircle>()
                .Where(c => c.IsVisible)
                .Select(c => insert.ToWorld(c.Center))
                .ToList();

            var attributes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (DrawingAttribute attribute in insert.Attributes)
            {
                if (!string.IsNullOrWhiteSpace(attribute.Tag))
                    attributes[attribute.Tag.Trim()] = attribute.Value;
            }

            markers.Add(new OpeningMarker(
                insert.Handle,
                blockName,
                insert.Layer,
                definition,
                localRectangle.Select(insert.ToWorld).ToList(),
                hingePoints,
                attributes));
        }

        return new OpeningReadResult(markers, issues);
    }

    /// <summary>
    /// Finds the first closed polyline with 4 distinct vertices (a repeated closing vertex is
    /// dropped). Bulges are ignored.
    /// </summary>
    private static bool TryFindRectangle(IEnumerable<DrawingEntity> entities, out List<Vector2> rectangle)
    {
        foreach (DrawingPolyline polyline in entities.OfType<DrawingPolyline>())
        {
            List<Vector2> vertices = polyline.Points.ToList();
            if (vertices.Count == 5 && Vector2.Distance(vertices[0], vertices[4]) < 1e-6)
                vertices.RemoveAt(4);

            bool closed = polyline.IsClosed || vertices.Count == 4;
            if (closed && vertices.Count == 4)
            {
                rectangle = vertices;
                return true;
            }
        }

        rectangle = new List<Vector2>();
        return false;
    }
}
