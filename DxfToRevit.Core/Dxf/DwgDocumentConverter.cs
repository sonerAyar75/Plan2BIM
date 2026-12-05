using Cad = ACadSharp;
using CadEntities = ACadSharp.Entities;
using CadTables = ACadSharp.Tables;
using netDxf;
using netDxf.Blocks;
using netDxf.Collections;
using netDxf.Entities;
using netDxf.Tables;

namespace DxfToRevit.Core.Dxf;

/// <summary>
/// Reads a DWG file with ACadSharp and turns it into the netDxf <see cref="DxfDocument"/> every
/// reader of the add-in works on, so that a DWG is read exactly like a DXF: an intermediate layer,
/// the readers stay as they are.
/// </summary>
/// <remarks>
/// Only what the readers use is carried over: layers (colour, on/off, frozen), lines, arcs,
/// circles, polylines (with their bulges), texts and multiline texts, and block references with
/// their attributes and block definitions. A dynamic block's anonymous block (<c>*U12</c>) keeps its
/// link to the block it comes from (<c>AcDbBlockRepBTag</c>), as in a DXF, so that
/// <see cref="DynamicBlockNameResolver"/> finds <c>door</c> or <c>window</c>. Other entities
/// (hatches, dimensions, ...) are left out and counted in <see cref="Skipped"/>. Model space only.
/// </remarks>
public sealed class DwgDocumentConverter
{
    private readonly DxfDocument _target = new(netDxf.Header.DxfVersion.AutoCad2018);
    private readonly Dictionary<string, Layer> _layers = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<CadTables.BlockRecord, Block> _blocks = new();
    private readonly Dictionary<string, int> _skipped = new(StringComparer.Ordinal);

    /// <summary>Entity types left out, by ACadSharp type name, with how many there were.</summary>
    public IReadOnlyDictionary<string, int> Skipped => _skipped;

    /// <summary>Reads a DWG file into a netDxf document.</summary>
    /// <param name="filePath">Path of the DWG file.</param>
    /// <param name="skipped">Entity types left out, with their counts.</param>
    /// <exception cref="InvalidDataException">The file could not be read as DWG.</exception>
    public static DxfDocument Read(string filePath, out IReadOnlyDictionary<string, int> skipped)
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

        var converter = new DwgDocumentConverter();
        DxfDocument document = converter.Convert(source);
        skipped = converter.Skipped;
        return document;
    }

    /// <summary>Turns an ACadSharp document into a netDxf document.</summary>
    /// <param name="source">The document read by ACadSharp.</param>
    /// <exception cref="ArgumentNullException"><paramref name="source"/> is <c>null</c>.</exception>
    public DxfDocument Convert(Cad.CadDocument source)
    {
        ArgumentNullException.ThrowIfNull(source);

        foreach (CadTables.Layer layer in source.Layers)
            LayerOf(layer);

        foreach (CadEntities.Entity entity in source.Entities)
        {
            EntityObject? converted = ConvertEntity(entity);
            if (converted is not null)
                _target.Entities.Add(converted);
        }

        LinkDynamicBlocks();
        return _target;
    }

    /// <summary>The netDxf layer of an ACadSharp layer, made once.</summary>
    private Layer LayerOf(CadTables.Layer? layer)
    {
        string name = layer?.Name ?? "0";
        if (_layers.TryGetValue(name, out Layer? existing))
            return existing;

        Layer target = name == "0" ? _target.Layers["0"] : new Layer(name);
        if (layer is not null)
        {
            if (layer.Color.Index is > 0 and < 256)
                target.Color = new AciColor(layer.Color.Index);
            target.IsVisible = layer.IsOn;
            target.IsFrozen = layer.Flags.HasFlag(CadTables.LayerFlags.Frozen);
        }

        if (name != "0")
            _target.Layers.Add(target);
        return _layers[name] = target;
    }

    /// <summary>The netDxf entity of an ACadSharp entity, or <c>null</c> (counted) for a kind the readers do not use.</summary>
    private EntityObject? ConvertEntity(CadEntities.Entity entity)
    {
        EntityObject? result = entity switch
        {
            CadEntities.Line line => new Line(V3(line.StartPoint), V3(line.EndPoint)) { Normal = V3(line.Normal) },
            CadEntities.Arc arc => new Arc(V3(arc.Center), arc.Radius, Degrees(arc.StartAngle), Degrees(arc.EndAngle)) { Normal = V3(arc.Normal) },
            CadEntities.Circle circle => new Circle(V3(circle.Center), circle.Radius) { Normal = V3(circle.Normal) },
            CadEntities.LwPolyline poly => Polyline(poly),
            CadEntities.Polyline2D poly => Polyline(poly),
            CadEntities.AttributeEntity => null,
            CadEntities.TextEntity text => new Text(text.Value ?? string.Empty, V3(text.InsertPoint), text.Height > 0 ? text.Height : 1)
            {
                Rotation = Degrees(text.Rotation),
                Normal = V3(text.Normal)
            },
            CadEntities.MText text => new MText(text.Value ?? string.Empty, V3(text.InsertPoint), text.Height > 0 ? text.Height : 1, text.RectangleWidth)
            {
                Rotation = Degrees(text.Rotation),
                Normal = V3(text.Normal)
            },
            CadEntities.Insert insert => Insert(insert),
            _ => null
        };

        if (result is null)
        {
            if (entity is not CadEntities.AttributeEntity)
                _skipped[entity.GetType().Name] = _skipped.GetValueOrDefault(entity.GetType().Name) + 1;
            return null;
        }

        result.Layer = LayerOf(entity.Layer);
        if (!entity.Color.IsByLayer && !entity.Color.IsByBlock && entity.Color.Index is > 0 and < 256)
            result.Color = new AciColor(entity.Color.Index);
        return result;
    }

    /// <summary>A lightweight polyline as a netDxf polyline, its bulges kept.</summary>
    private static Polyline2D Polyline(CadEntities.LwPolyline poly) =>
        new(poly.Vertices.Select(v => new Polyline2DVertex(v.Location.X, v.Location.Y, v.Bulge)), poly.IsClosed)
        {
            Elevation = poly.Elevation,
            Normal = V3(poly.Normal)
        };

    /// <summary>An old-style 2D polyline as a netDxf polyline, its bulges kept.</summary>
    private static Polyline2D Polyline(CadEntities.Polyline2D poly) =>
        new(poly.Vertices.Select(v => new Polyline2DVertex(v.Location.X, v.Location.Y, v.Bulge)), poly.IsClosed)
        {
            Normal = V3(poly.Normal)
        };

    /// <summary>A block reference with its attribute values, its block made on first use.</summary>
    private Insert Insert(CadEntities.Insert insert)
    {
        var target = new Insert(BlockOf(insert.Block), V3(insert.InsertPoint))
        {
            Scale = new Vector3(insert.XScale, insert.YScale, insert.ZScale),
            Rotation = Degrees(insert.Rotation),
            Normal = V3(insert.Normal)
        };

        foreach (CadEntities.AttributeEntity attribute in insert.Attributes)
        {
            netDxf.Entities.Attribute? match = target.Attributes.AttributeWithTag(attribute.Tag);
            if (match is not null)
                match.Value = attribute.Value ?? string.Empty;
        }

        return target;
    }

    /// <summary>The netDxf block of a block record: its entities, attribute definitions and base point; made once.</summary>
    private Block BlockOf(CadTables.BlockRecord record)
    {
        if (_blocks.TryGetValue(record, out Block? existing))
            return existing;

        var entities = new List<EntityObject>();
        foreach (CadEntities.Entity entity in record.Entities.Where(e => e is not CadEntities.AttributeDefinition))
        {
            EntityObject? converted = ConvertEntity(entity);
            if (converted is not null)
                entities.Add(converted);
        }

        var definitions = record.AttributeDefinitions.Select(d => new AttributeDefinition(d.Tag)
        {
            Position = V3(d.InsertPoint),
            Height = d.Height > 0 ? d.Height : 1,
            Value = d.Value ?? string.Empty,
            Prompt = d.Prompt ?? string.Empty
        }).ToList();

        // netDxf takes no * in a name: an anonymous block (*U12) becomes _U12; its link to its source block is kept.
        var block = new Block(record.Name.Replace('*', '_'), entities, definitions)
        {
            Origin = V3(record.BlockEntity?.BasePoint ?? new CSMath.XYZ(0, 0, 0))
        };
        _blocks[record] = block;
        if (!_target.Blocks.Contains(block.Name))
            _target.Blocks.Add(block);
        return block;
    }

    /// <summary>
    /// Gives each anonymous block of a dynamic block the link to its source block, as AutoCAD writes
    /// it in a DXF (application <c>AcDbBlockRepBTag</c>, the source record's handle).
    /// </summary>
    private void LinkDynamicBlocks()
    {
        // A source block not referenced yet is made on the way, so the blocks are listed first.
        foreach ((CadTables.BlockRecord record, Block block) in _blocks.ToList())
        {
            if (record.Source is not CadTables.BlockRecord source)
                continue;

            Block original = BlockOf(source);
            if (block.Record is null || original.Record?.Handle is not string handle)
                continue;

            var app = _target.ApplicationRegistries.Contains(DynamicBlockNameResolver.BlockRepresentationAppId)
                ? _target.ApplicationRegistries[DynamicBlockNameResolver.BlockRepresentationAppId]
                : _target.ApplicationRegistries.Add(new ApplicationRegistry(DynamicBlockNameResolver.BlockRepresentationAppId));
            var data = new XData(app);
            data.XDataRecord.Add(new XDataRecord(XDataCode.Int16, (short)1));
            data.XDataRecord.Add(new XDataRecord(XDataCode.DatabaseHandle, handle));
            block.Record.XData.Add(data);
        }
    }

    private static Vector3 V3(CSMath.XYZ p) => new(p.X, p.Y, p.Z);

    private static double Degrees(double radians) => radians * 180.0 / Math.PI;
}
