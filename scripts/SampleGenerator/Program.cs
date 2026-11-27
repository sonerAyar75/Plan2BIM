using netDxf;
using netDxf.Blocks;
using netDxf.Entities;
using netDxf.Header;
using netDxf.Tables;

// A 12 x 8 m flat: living room and open kitchen (separated by a ROOM-SEPARATION line), bedroom and
// bath. Outer walls 20 cm, inner walls 10 cm, two columns, three doors, four windows, one vent opening, one slab,
// room labels, one drawn finish and level marks (the bath 2 cm lower). Units: millimetres.
// Usage: dotnet run --project scripts/SampleGenerator -- Samples/SampleRooms.dxf
//        dotnet run --project scripts/SampleGenerator -- --template Samples/DxfToRevit-Template.dxf
if (args.Length > 0 && args[0] == "--template")
{
    Template.Write(args.Length > 1 ? args[1] : "DxfToRevit-Template.dxf");
    return;
}

var doc = new DxfDocument(DxfVersion.AutoCad2018);

Layer L(string name, short color)
{
    if (!doc.Layers.Contains(name))
        doc.Layers.Add(new Layer(name) { Color = new AciColor(color) });
    return doc.Layers[name];
}

Layer wall20 = L("WALL-20", 7), wall10 = L("WALL-10", 8), column = L("COLUMN", 1);
Layer slab = L("FLOOR-STRUCTURAL-15", 5), sep = L("ROOM-SEPARATION", 6), notes = L("NOTES", 9), openings = L("OPENINGS", 3);

void Line(Layer layer, double x1, double y1, double x2, double y2) =>
    doc.Entities.Add(new Line(new Vector2(x1, y1), new Vector2(x2, y2)) { Layer = layer });

void Horizontal(Layer layer, double y, params (double From, double To)[] parts)
{
    foreach (var (from, to) in parts) Line(layer, from, y, to, y);
}

void Vertical(Layer layer, double x, params (double From, double To)[] parts)
{
    foreach (var (from, to) in parts) Line(layer, x, from, x, to);
}

void Rect(Layer layer, double x1, double y1, double x2, double y2) =>
    doc.Entities.Add(new Polyline2D(new[] { new Vector2(x1, y1), new Vector2(x2, y1), new Vector2(x2, y2), new Vector2(x1, y2) }, true) { Layer = layer });

void Label(string layer, string text, double x, double y) =>
    doc.Entities.Add(new Text(text, new Vector2(x, y), 250) { Layer = L(layer, 4) });

// Walls: both faces as lines, with gaps at the doors and windows.
Horizontal(wall20, 0, (0, 2500), (3700, 8500), (9100, 12000));          // bottom, outer face
Horizontal(wall20, 200, (200, 2500), (3700, 8500), (9100, 11800));      // bottom, inner face
Horizontal(wall20, 8000, (0, 2000), (3500, 8000), (9500, 12000));       // top, outer face
Horizontal(wall20, 7800, (200, 2000), (3500, 8000), (9500, 11800));     // top, inner face
Vertical(wall20, 0, (0, 2500), (3500, 8000));                            // left, outer face (entrance gap)
Vertical(wall20, 200, (200, 2500), (3500, 7800));                        // left, inner face
Vertical(wall20, 12000, (0, 8000));                                      // right, outer face
Vertical(wall20, 11800, (200, 7800));                                    // right, inner face
Vertical(wall10, 6000, (200, 1500), (2300, 5500), (6400, 7800));        // inner wall, left face
Vertical(wall10, 6100, (200, 1500), (2300, 5500), (6400, 7800));        // inner wall, right face
Horizontal(wall10, 4000, (6100, 10000), (10400, 11800));                 // bath / bedroom wall (vent opening)
Horizontal(wall10, 4100, (6100, 10000), (10400, 11800));

// Columns: a square one in the living room, a round one in the kitchen.
Rect(column, 2850, 5350, 3150, 5650);
doc.Entities.Add(new Circle(new Vector2(4500, 2000), 150) { Layer = column });

// Opening blocks (see Blocks.Opening), scaled to width x wall thickness.
Block door = Blocks.Opening("door", hinge: true, sill: false);
Block window = Blocks.Opening("window", hinge: true, sill: true);
Block opening = Blocks.Opening("opening", hinge: false, sill: true);

void Place(Block block, double x, double y, double width, double thickness, double rotation, params (string Tag, string Value)[] values)
{
    var insert = new Insert(block, new Vector2(x, y)) { Scale = new Vector3(width, thickness, 1), Rotation = rotation, Layer = openings };
    foreach (var (tag, value) in values)
        insert.Attributes.AttributeWithTag(tag).Value = value;
    doc.Entities.Add(insert);
}

// Doors (rotation 90: along +Y, across -X; the hinge face is at the insertion x).
Place(door, 200, 2500, 1000, 200, 90, ("TYPE", "D100"), ("HEIGHT", "220"));   // entrance, opens into the kitchen
Place(door, 6100, 5500, 900, 100, 90, ("TYPE", "D90"), ("HEIGHT", "210"));    // living room -> bedroom
Place(door, 6100, 1500, 800, 100, 90, ("TYPE", "D80"), ("HEIGHT", "210"));    // kitchen -> bath

// Windows: top wall from the inner face; bottom wall turned 180 degrees so the hinge is inside.
Place(window, 2000, 7800, 1500, 200, 0, ("TYPE", "W150"), ("HEIGHT", "150"), ("SILL_HEIGHT", "90"));   // living room
Place(window, 8000, 7800, 1500, 200, 0, ("TYPE", "W150"), ("HEIGHT", "150"), ("SILL_HEIGHT", "90"));   // bedroom
Place(window, 3700, 200, 1200, 200, 180, ("TYPE", "W120"), ("HEIGHT", "120"), ("SILL_HEIGHT", "110")); // kitchen
Place(window, 9100, 200, 600, 200, 180, ("TYPE", "W60"), ("HEIGHT", "60"), ("SILL_HEIGHT", "150"));    // bath

// Empty opening: a vent between bath and bedroom, 40 x 40 cm at 180 cm (no family, cut into the wall).
Place(opening, 10000, 4000, 400, 100, 0, ("TYPE", "V40"), ("HEIGHT", "40"), ("SILL_HEIGHT", "180"));

// Floors: the slab over the whole flat, the bath drawn as an outline between the wall faces, the
// other rooms given their finish by a text, and the line between living room and kitchen.
Rect(slab, 0, 0, 12000, 8000);
Rect(L("FLOOR-FINISH-CERAMIC-ANTISLIP-1", 4), 6100, 200, 11800, 4000);
Label("FLOOR-FINISH-PARQUET-2", "Living room", 1500, 6500);
Label("FLOOR-FINISH-CERAMIC-1", "Kitchen", 1500, 1000);
Label("FLOOR-FINISH-CARPET-2", "Bedroom", 8000, 6000);
Line(sep, 200, 4000, 6000, 4000);

// Level marks: a triangle block with a LEVEL attribute on FLOOR-LEVEL. The storey is at ±0.00;
// the bath is 2 cm lower, so water stays in it (its screed is 2 cm thinner).
var levelBlock = Blocks.Level();
Layer levels = L("FLOOR-LEVEL", 2);

void Level(string value, double x, double y)
{
    var insert = new Insert(levelBlock, new Vector2(x, y)) { Layer = levels };
    insert.Attributes.AttributeWithTag("LEVEL").Value = value;
    doc.Entities.Add(insert);
}

Level("±0.00", 1500, 7000);   // living room
Level("±0.00", 1500, 1600);   // kitchen
Level("±0.00", 8000, 6600);   // bedroom
Level("-0.02", 8000, 2000);   // bath

doc.Entities.Add(new MText(
    "DxfToRevit sample: walls WALL-20 / WALL-10, columns COLUMN, door, window and opening blocks with TYPE, HEIGHT, SILL_HEIGHT,\\P" +
    "slab FLOOR-STRUCTURAL-15, room labels on FLOOR-FINISH-<code>-<cm>, bath drawn on FLOOR-FINISH-CERAMIC-ANTISLIP-1,\\P" +
    "living room and kitchen separated on ROOM-SEPARATION, level marks on FLOOR-LEVEL (bath -0.02).\\P" +
    "This note is on NOTES and is not imported.",
    new Vector2(0, -600), 150, 12000) { Layer = notes });

string path = args.Length > 0 ? args[0] : "SampleRooms.dxf";
doc.Save(path);
Console.WriteLine($"Saved {Path.GetFullPath(path)}");
