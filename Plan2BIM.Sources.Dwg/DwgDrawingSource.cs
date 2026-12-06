using CSMath;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Geometry;
using Cad = ACadSharp;
using CadEntities = ACadSharp.Entities;
using CadTables = ACadSharp.Tables;
using Vector2 = Plan2BIM.Core.Geometry.Vector2;

namespace Plan2BIM.Sources.Dwg;

/// <summary>
/// Reads DWG files with ACadSharp into the Plan2BIM drawing model (<see cref="PlanDrawing"/>).
/// </summary>
/// <remarks>
/// What the readers use is carried over: layers (on/off, frozen), lines, arcs, circles, polylines
/// with their bulges, texts and multiline texts (as plain text), and block references with their
/// attributes and block definitions. A stretched dynamic block's anonymous block (<c>*U12</c>) is
/// given the name of the block it comes from (<c>door</c>). Geometry stored in an entity's own
/// coordinates (OCS) is turned into world coordinates seen from above (<see cref="ObjectCoordinates"/>).
/// Other entities (hatches, dimensions, ...) are counted in <see cref="PlanDrawing.SkippedEntities"/>.
/// Model space only.
/// </remarks>
public sealed class DwgDrawingSource : IDrawingSource
{
    /// <inheritdoc />
    public string Format => "DWG";

    /// <inheritdoc />
    public IReadOnlyList<string> Extensions { get; } = new[] { ".dwg" };

    /// <inheritdoc />
    public PlanDrawing Read(string filePath)
    {
        Cad.CadDocument source;
        try
        {
            source = Cad.IO.DwgReader.Read(filePath);
        }
        catch (Exception ex)
        {
            throw new InvalidDataException($"DWG file could not be read: {filePath} ({ex.Message})", ex);
        }

        return FromDocument(source);
    }

    /// <summary>Turns a document read by ACadSharp into the drawing model.</summary>
    /// <param name="document">The document.</param>
    /// <returns>The drawing, hidden layers kept.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="document"/> is <c>null</c>.</exception>
    public static PlanDrawing FromDocument(Cad.CadDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return new Converter().Convert(document);
    }

    /// <summary>One conversion: the blocks are converted once and shared by their references.</summary>
    private sealed class Converter
    {
        private readonly Dictionary<CadTables.BlockRecord, DrawingBlock> _blocks = new();
        private readonly Dictionary<string, int> _skipped = new(StringComparer.Ordinal);

        public PlanDrawing Convert(Cad.CadDocument document)
        {
            var layers = document.Layers
                .Select(l => new DrawingLayer(l.Name, l.IsOn, l.Flags.HasFlag(CadTables.LayerFlags.Frozen)))
                .ToList();
            var entities = new List<DrawingEntity>();
            foreach (CadEntities.Entity entity in document.Entities)
            {
                if (ConvertEntity(entity) is DrawingEntity converted)
                    entities.Add(converted);
            }

            return new PlanDrawing(entities, layers, _skipped, DrawingUnits.Parse(document.Header.InsUnits.ToString()));
        }

        private DrawingEntity? ConvertEntity(CadEntities.Entity entity)
        {
            string handle = entity.Handle.ToString("X");
            string layer = entity.Layer?.Name ?? "0";
            DrawingEntity? result = entity switch
            {
                CadEntities.Line line => new DrawingLine(handle, layer, Facing(line.Normal), Plan(line.StartPoint), Plan(line.EndPoint)),
                CadEntities.Arc arc => ConvertArc(arc, handle, layer),
                CadEntities.Circle circle => new DrawingCircle(handle, layer, Facing(circle.Normal),
                    World(circle.Normal, circle.Center), circle.Radius, !entity.IsInvisible),
                CadEntities.LwPolyline poly => ConvertPolyline(handle, layer, poly.Normal, poly.Elevation, poly.IsClosed,
                    poly.Vertices.Select(v => (v.Location.X, v.Location.Y, v.Bulge))),
                CadEntities.Polyline2D poly => ConvertPolyline(handle, layer, poly.Normal, poly.Elevation, poly.IsClosed,
                    poly.Vertices.Select(v => (v.Location.X, v.Location.Y, v.Bulge))),
                CadEntities.AttributeEntity or CadEntities.AttributeDefinition => null,
                CadEntities.TextEntity text => new DrawingText(handle, layer, Facing(text.Normal),
                    World(text.Normal, text.InsertPoint), text.Value ?? string.Empty),
                CadEntities.MText text => new DrawingText(handle, layer, Facing(text.Normal),
                    Plan(text.InsertPoint), text.PlainText ?? string.Empty),
                CadEntities.Insert insert => ConvertInsert(insert, handle, layer),
                _ => null
            };

            if (result is null && entity is not (CadEntities.AttributeEntity or CadEntities.AttributeDefinition))
            {
                string kind = entity.GetType().Name;
                _skipped[kind] = _skipped.GetValueOrDefault(kind) + 1;
            }

            return result;
        }

        /// <summary>
        /// An arc counter-clockwise seen from above. Its centre and angles are in its own
        /// coordinates; seen from below (normal −Z) the X axis points the other way, so an angle θ
        /// is π − θ and the arc runs the other way round.
        /// </summary>
        private static DrawingArc ConvertArc(CadEntities.Arc arc, string handle, string layer)
        {
            PlanFacing facing = Facing(arc.Normal);
            Vector2 center = World(arc.Normal, arc.Center);
            Arc2D geometry = facing == PlanFacing.Down
                ? Arc2D.FromAngles(center, arc.Radius, Math.PI - arc.EndAngle, Math.PI - arc.StartAngle)
                : Arc2D.FromAngles(center, arc.Radius, arc.StartAngle, arc.EndAngle);
            return new DrawingArc(handle, layer, facing, geometry);
        }

        /// <summary>
        /// A polyline in world coordinates; seen from below its bulges change sign, as an arc
        /// counter-clockwise seen along −Z runs clockwise seen from above. A tilted polyline keeps
        /// its own coordinates.
        /// </summary>
        private static DrawingPolyline ConvertPolyline(
            string handle, string layer, XYZ normal, double elevation, bool isClosed,
            IEnumerable<(double X, double Y, double Bulge)> vertices)
        {
            PlanFacing facing = Facing(normal);
            List<DrawingVertex> converted = vertices.Select(v => facing == PlanFacing.Tilted
                    ? new DrawingVertex(new Vector2(v.X, v.Y), v.Bulge)
                    : new DrawingVertex(World(normal, new XYZ(v.X, v.Y, elevation)), facing == PlanFacing.Down ? -v.Bulge : v.Bulge))
                .ToList();
            return new DrawingPolyline(handle, layer, facing, converted, isClosed);
        }

        private DrawingBlockReference ConvertInsert(CadEntities.Insert insert, string handle, string layer)
        {
            CadTables.BlockRecord? record = insert.Block;
            return new DrawingBlockReference(
                handle,
                layer,
                Facing(insert.Normal),
                record is null ? string.Empty : NameOf(record),
                World(insert.Normal, insert.InsertPoint),
                insert.Rotation * 180.0 / Math.PI,
                insert.XScale,
                insert.YScale,
                insert.Attributes.Select(a => new DrawingAttribute(a.Tag ?? string.Empty, a.Value ?? string.Empty)).ToList(),
                record is null ? null : BlockOf(record));
        }

        /// <summary>The name of a block; for the anonymous block of a stretched dynamic block, the dynamic block's.</summary>
        private static string NameOf(CadTables.BlockRecord record) =>
            record.Source is CadTables.BlockRecord source && !string.IsNullOrEmpty(source.Name) ? source.Name : record.Name;

        /// <summary>The block definition, converted once.</summary>
        private DrawingBlock BlockOf(CadTables.BlockRecord record)
        {
            if (_blocks.TryGetValue(record, out DrawingBlock? existing))
                return existing;

            var entities = new List<DrawingEntity>();
            XYZ origin = record.BlockEntity?.BasePoint ?? XYZ.Zero;
            var result = new DrawingBlock(record.Name, new Vector2(origin.X, origin.Y), entities);
            _blocks[record] = result;
            foreach (CadEntities.Entity entity in record.Entities)
            {
                if (ConvertEntity(entity) is DrawingEntity converted)
                    entities.Add(converted);
            }

            return result;
        }

        private static PlanFacing Facing(XYZ normal) => PlanFacings.Of(normal.X, normal.Y, normal.Z);

        private static Vector2 Plan(XYZ point) => new(point.X, point.Y);

        private static Vector2 World(XYZ normal, XYZ point)
        {
            (double x, double y, _) = ObjectCoordinates.ToWorld((normal.X, normal.Y, normal.Z), (point.X, point.Y, point.Z));
            return new Vector2(x, y);
        }
    }
}
