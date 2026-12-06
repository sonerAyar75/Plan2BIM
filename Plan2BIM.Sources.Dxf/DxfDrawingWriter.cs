using netDxf;
using netDxf.Blocks;
using netDxf.Entities;
using netDxf.Tables;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;

namespace Plan2BIM.Sources.Dxf;

/// <summary>
/// Writes a <see cref="PlanDrawing"/> into a netDxf document, so a drawing read from any source
/// can be saved as DXF (for example with the simulation layers of <see cref="DxfSimulationWriter"/>).
/// </summary>
/// <remarks>
/// Every entity is written seen from above (normal +Z) in world coordinates, as the model holds
/// it; tilted entities are left out. Block references keep their blocks; attributes are not written.
/// </remarks>
public static class DxfDrawingWriter
{
    /// <summary>A netDxf document holding the layers and the entities of the drawing.</summary>
    /// <param name="drawing">The drawing.</param>
    /// <exception cref="ArgumentNullException"><paramref name="drawing"/> is <c>null</c>.</exception>
    public static DxfDocument ToDocument(PlanDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);

        var document = new DxfDocument();
        var layers = new Dictionary<string, Layer>(StringComparer.OrdinalIgnoreCase);
        var blocks = new Dictionary<DrawingBlock, Block>();
        foreach (DrawingLayer layer in drawing.Layers)
            LayerOf(layer.Name).IsVisible = layer.IsOn;

        foreach (DrawingEntity entity in drawing.Entities)
        {
            if (Convert(entity) is EntityObject converted)
                document.Entities.Add(converted);
        }

        return document;

        Layer LayerOf(string name)
        {
            if (layers.TryGetValue(name, out Layer? existing))
                return existing;
            Layer layer = document.Layers.Contains(name) ? document.Layers[name] : document.Layers.Add(new Layer(name));
            return layers[name] = layer;
        }

        EntityObject? Convert(DrawingEntity entity)
        {
            if (!entity.IsInPlan)
                return null;

            EntityObject? result = entity switch
            {
                DrawingLine line => new Line(V3(line.Start), V3(line.End)),
                DrawingArc { Arc.IsFullCircle: true } arc => new Circle(V3(arc.Arc.Center), arc.Arc.Radius),
                DrawingArc arc => new Arc(V3(arc.Arc.Center), arc.Arc.Radius,
                    Degrees(arc.Arc.StartAngle), Degrees(arc.Arc.StartAngle + arc.Arc.SweepAngle)),
                DrawingCircle circle => new Circle(V3(circle.Center), circle.Radius) { IsVisible = circle.IsVisible },
                DrawingPolyline polyline => new Polyline2D(
                    polyline.Vertices.Select(v => new Polyline2DVertex(v.Position.X, v.Position.Y, v.Bulge)), polyline.IsClosed),
                DrawingText text => new Text(text.Value, V3(text.Position), 100),
                DrawingBlockReference { Block: not null } insert => new Insert(BlockOf(insert.Block), V3(insert.Position))
                {
                    Rotation = insert.RotationDegrees,
                    Scale = new Vector3(insert.ScaleX, insert.ScaleY, 1)
                },
                _ => null
            };

            if (result is not null)
                result.Layer = LayerOf(entity.Layer);
            return result;
        }

        Block BlockOf(DrawingBlock block)
        {
            if (blocks.TryGetValue(block, out Block? existing))
                return existing;

            // netDxf takes no * in a block name: an anonymous block (*U12) is written as _U12.
            string name = block.Name.Replace('*', '_');
            while (document.Blocks.Contains(name))
                name += "_";
            var entities = block.Entities.Select(Convert).OfType<EntityObject>().ToList();
            var result = new Block(name, entities) { Origin = V3(block.Origin) };
            return blocks[block] = result;
        }
    }

    private static Vector3 V3(Plan2BIM.Core.Geometry.Vector2 point) => new(point.X, point.Y, 0);

    private static double Degrees(double radians) => radians * 180.0 / Math.PI;
}
