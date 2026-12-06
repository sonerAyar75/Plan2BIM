using netDxf;
using netDxf.Blocks;
using netDxf.Entities;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;

namespace Plan2BIM.Sources.Dxf;

/// <summary>
/// Reads DXF files with netDxf into the Plan2BIM drawing model (<see cref="PlanDrawing"/>).
/// </summary>
/// <remarks>
/// What the readers use is carried over: layers (on/off, frozen), lines, arcs, circles, 2D
/// polylines with their bulges, texts and multiline texts (as plain text), and block references
/// with their attributes and block definitions. A stretched dynamic block (<c>*U26</c>) is given the
/// name of its dynamic block (<see cref="DynamicBlockNameResolver"/>). Geometry is turned into world
/// coordinates seen from above: a polyline or arc drawn from below (normal −Z) is mirrored back.
/// Other entities (hatches, dimensions, ...) are counted in <see cref="PlanDrawing.SkippedEntities"/>.
/// Model space only.
/// </remarks>
public sealed class DxfDrawingSource : IDrawingSource
{
    /// <inheritdoc />
    public string Format => "DXF";

    /// <inheritdoc />
    public IReadOnlyList<string> Extensions { get; } = new[] { ".dxf" };

    /// <inheritdoc />
    public PlanDrawing Read(string filePath)
    {
        DxfDocument document;
        try
        {
            document = DxfDocument.Load(filePath)
                       ?? throw new InvalidDataException($"DXF file could not be read: {filePath}");
        }
        catch (Exception ex) when (ex is not InvalidDataException and not FileNotFoundException)
        {
            throw new InvalidDataException($"DXF file could not be read or has an invalid format: {filePath}", ex);
        }

        return FromDocument(document);
    }

    /// <summary>Turns a loaded netDxf document into the drawing model.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The drawing, hidden layers kept.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public static PlanDrawing FromDocument(DxfDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new Converter(document).Convert();
    }

    /// <summary>One conversion: the blocks are converted once and shared by their references.</summary>
    private sealed class Converter
    {
        private readonly DxfDocument _document;
        private readonly DynamicBlockNameResolver _names;
        private readonly Dictionary<Block, DrawingBlock> _blocks = new();
        private readonly Dictionary<string, int> _skipped = new(StringComparer.Ordinal);

        public Converter(DxfDocument document)
        {
            _document = document;
            _names = new DynamicBlockNameResolver(document);
        }

        public PlanDrawing Convert()
        {
            var layers = _document.Layers.Select(l => new DrawingLayer(l.Name, l.IsVisible, l.IsFrozen)).ToList();
            var entities = new List<DrawingEntity>();
            foreach (EntityObject entity in _document.Entities.All)
            {
                if (ConvertEntity(entity) is DrawingEntity converted)
                    entities.Add(converted);
            }

            return new PlanDrawing(entities, layers, _skipped, DrawingUnits.Parse(_document.DrawingVariables.InsUnits.ToString()));
        }

        private DrawingEntity? ConvertEntity(EntityObject entity)
        {
            string handle = entity.Handle ?? string.Empty;
            string layer = entity.Layer?.Name ?? string.Empty;
            DrawingEntity? result = entity switch
            {
                Line line => new DrawingLine(handle, layer, Facing(line.Normal), Plan(line.StartPoint), Plan(line.EndPoint)),
                Arc arc => ConvertArc(arc, handle, layer),
                Circle circle => new DrawingCircle(handle, layer, Facing(circle.Normal), Plan(circle.Center), circle.Radius, circle.IsVisible),
                Polyline2D polyline => ConvertPolyline(polyline, handle, layer),
                Text text => new DrawingText(handle, layer, Facing(text.Normal), Plan(text.Position), text.Value ?? string.Empty),
                MText text => new DrawingText(handle, layer, Facing(text.Normal), Plan(text.Position), text.PlainText() ?? string.Empty),
                Insert insert => ConvertInsert(insert, handle, layer),
                _ => null
            };

            if (result is null)
            {
                string kind = entity.GetType().Name;
                _skipped[kind] = _skipped.GetValueOrDefault(kind) + 1;
            }

            return result;
        }

        /// <summary>
        /// An arc counter-clockwise seen from above. netDxf gives the centre in world coordinates
        /// and the angles in the arc's own coordinates; seen from below (normal −Z) its X axis
        /// points the other way, so an angle θ is π − θ and the arc runs the other way round.
        /// </summary>
        private static DrawingArc ConvertArc(Arc arc, string handle, string layer)
        {
            PlanFacing facing = Facing(arc.Normal);
            double start = Radians(arc.StartAngle), end = Radians(arc.EndAngle);
            Arc2D geometry = facing == PlanFacing.Down
                ? Arc2D.FromAngles(Plan(arc.Center), arc.Radius, Math.PI - end, Math.PI - start)
                : Arc2D.FromAngles(Plan(arc.Center), arc.Radius, start, end);
            return new DrawingArc(handle, layer, facing, geometry);
        }

        /// <summary>
        /// A polyline in world coordinates. Its vertices are stored in its own coordinates (the
        /// OCS of its normal): seen from below they are mirrored, so they are turned into world
        /// coordinates and the bulges change sign. A tilted polyline keeps its own coordinates.
        /// </summary>
        private static DrawingPolyline ConvertPolyline(Polyline2D polyline, string handle, string layer)
        {
            PlanFacing facing = Facing(polyline.Normal);
            List<DrawingVertex> vertices;
            if (facing == PlanFacing.Tilted)
            {
                vertices = polyline.Vertexes.Select(v => new DrawingVertex(new Vector2(v.Position.X, v.Position.Y), v.Bulge)).ToList();
            }
            else
            {
                Vector3 normal = Vector3.Normalize(polyline.Normal);
                vertices = polyline.Vertexes.Select(v =>
                {
                    Vector3 world = MathHelper.Transform(
                        new Vector3(v.Position.X, v.Position.Y, polyline.Elevation), normal,
                        CoordinateSystem.Object, CoordinateSystem.World);
                    return new DrawingVertex(new Vector2(world.X, world.Y), facing == PlanFacing.Down ? -v.Bulge : v.Bulge);
                }).ToList();
            }

            return new DrawingPolyline(handle, layer, facing, vertices, polyline.IsClosed);
        }

        private DrawingBlockReference ConvertInsert(Insert insert, string handle, string layer) =>
            new(handle,
                layer,
                Facing(insert.Normal),
                insert.Block is null ? string.Empty : _names.Resolve(insert.Block),
                Plan(insert.Position),
                insert.Rotation,
                insert.Scale.X,
                insert.Scale.Y,
                insert.Attributes.Select(a => new DrawingAttribute(a.Tag ?? string.Empty, a.Value ?? string.Empty)).ToList(),
                insert.Block is null ? null : BlockOf(insert.Block));

        /// <summary>The block definition, converted once.</summary>
        private DrawingBlock BlockOf(Block block)
        {
            if (_blocks.TryGetValue(block, out DrawingBlock? existing))
                return existing;

            var entities = new List<DrawingEntity>();
            var result = new DrawingBlock(block.Name, Plan(block.Origin), entities);
            _blocks[block] = result;
            foreach (EntityObject entity in block.Entities)
            {
                if (ConvertEntity(entity) is DrawingEntity converted)
                    entities.Add(converted);
            }

            return result;
        }

        private static PlanFacing Facing(Vector3 normal) => PlanFacings.Of(normal.X, normal.Y, normal.Z);

        private static Vector2 Plan(Vector3 point) => new(point.X, point.Y);

        private static double Radians(double degrees) => degrees * Math.PI / 180.0;
    }
}
