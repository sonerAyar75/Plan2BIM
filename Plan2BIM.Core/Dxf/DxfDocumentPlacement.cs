using netDxf;
using netDxf.Entities;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Core.Dxf;

/// <summary>
/// Moves every entity of a loaded drawing to where the drawing is placed in the model (a linked
/// DWG that was moved or rotated in Revit), before the readers see it.
/// </summary>
/// <remarks>
/// Placing the drawing first keeps the readers and the import modules unchanged: they read the
/// moved drawing as if it had been drawn there, and the elements already in the model are compared
/// in the same coordinates. Block definitions stay as they are; their inserts are moved and turned
/// with their attributes.
/// </remarks>
public static class DxfDocumentPlacement
{
    /// <summary>Applies a placement to the model-space entities of a document.</summary>
    /// <param name="document">Loaded drawing; changed in place.</param>
    /// <param name="placement">Placement; nothing happens for <see cref="PlanTransform.Identity"/>.</param>
    /// <exception cref="ArgumentNullException">An argument is <c>null</c>.</exception>
    public static void Apply(DxfDocument document, PlanTransform placement)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(placement);
        if (placement.IsIdentity)
            return;

        Matrix3 rotation = placement.RotationMatrix();
        Vector3 translation = placement.Translation3();
        foreach (EntityObject entity in document.Entities.All.ToList())
            entity.TransformBy(rotation, translation);
    }
}
