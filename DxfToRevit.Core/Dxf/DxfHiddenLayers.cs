using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace DxfToRevit.Core.Dxf;

/// <summary>
/// Layers the user switched off or froze in the drawing: what is on them is not shown in AutoCAD,
/// so it is not imported either. The user can hide what should not reach Revit, or everything but
/// walls, columns, doors and windows to keep a large drawing fast.
/// </summary>
public static class DxfHiddenLayers
{
    /// <summary>Whether a layer is switched off or frozen.</summary>
    /// <param name="layer">Layer; <c>null</c> counts as visible.</param>
    public static bool IsHidden(Layer? layer) => layer is not null && (!layer.IsVisible || layer.IsFrozen);

    /// <summary>
    /// Removes the model space entities on hidden layers from the document, so no reader sees them.
    /// Entities inside blocks keep their layers: a block reference on a visible layer is read whole.
    /// </summary>
    /// <param name="document">Loaded document.</param>
    /// <returns>How many entities were removed.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public static int RemoveHiddenEntities(DxfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        List<EntityObject> hidden = document.Entities.All.Where(e => IsHidden(e.Layer)).ToList();
        foreach (EntityObject entity in hidden)
            document.Entities.Remove(entity);
        return hidden.Count;
    }
}
