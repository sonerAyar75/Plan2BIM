using netDxf;
using netDxf.Entities;
using netDxf.Header;
using netDxf.Tables;

/// <summary>
/// The drawing template: every layer DxfToRevit reads, with a colour and a description, the door,
/// window, opening and level blocks ready to insert, and a legend on NOTES. The legend draws the
/// blocks as plain lines, so importing the template creates nothing. Units: millimetres.
/// </summary>
internal static class Template
{
    private static readonly (string Name, short Color, string Description)[] Layers =
    {
        ("WALL-10", 8, "Wall 10 cm: draw both faces as lines"),
        ("WALL-15", 8, "Wall 15 cm: draw both faces as lines"),
        ("WALL-20", 7, "Wall 20 cm: draw both faces as lines"),
        ("WALL-25", 7, "Wall 25 cm: draw both faces as lines"),
        ("WALL-30", 7, "Wall 30 cm: draw both faces as lines"),
        ("COLUMN", 1, "Column: closed polyline or circle"),
        ("OPENINGS", 3, "Door, window and opening blocks"),
        ("FLOOR-STRUCTURAL-15", 5, "Slab 15 cm: closed outline"),
        ("FLOOR-STRUCTURAL-20", 5, "Slab 20 cm: closed outline"),
        ("FLOOR-FINISH-CERAMIC-1", 4, "Ceramic 1 cm: room label or closed outline"),
        ("FLOOR-FINISH-CERAMIC-ANTISLIP-1", 4, "Anti-slip ceramic 1 cm: room label or closed outline"),
        ("FLOOR-FINISH-PARQUET-2", 30, "Parquet 2 cm: room label or closed outline"),
        ("FLOOR-FINISH-LAMINATE-1", 30, "Laminate 1 cm: room label or closed outline"),
        ("FLOOR-FINISH-CARPET-2", 6, "Carpet 2 cm: room label or closed outline"),
        ("FLOOR-FINISH-MARBLE-3", 9, "Marble 3 cm: room label or closed outline"),
        ("ROOM-SEPARATION", 6, "Line dividing a room without a wall"),
        ("FLOOR-LEVEL", 2, "Level mark blocks (LEVEL in metres)"),
        ("NOTES", 9, "Notes: not imported")
    };

    /// <summary>Writes the template to <paramref name="path"/>.</summary>
    public static void Write(string path)
    {
        var doc = new DxfDocument(DxfVersion.AutoCad2018);
        doc.DrawingVariables.InsUnits = netDxf.Units.DrawingUnits.Millimeters;
        foreach (var (name, color, description) in Layers)
            doc.Layers.Add(new Layer(name) { Color = new AciColor(color), Description = description });
        Layer notes = doc.Layers["NOTES"];

        // The blocks, defined but not placed: insert them on OPENINGS and FLOOR-LEVEL.
        doc.Blocks.Add(Blocks.Opening("door", hinge: true, sill: false));
        doc.Blocks.Add(Blocks.Opening("window", hinge: true, sill: true));
        doc.Blocks.Add(Blocks.Opening("opening", hinge: false, sill: true));
        doc.Blocks.Add(Blocks.Level());

        void Text(string text, double x, double y, double height = 150, short? color = null) =>
            doc.Entities.Add(new Text(text, new Vector2(x, y), height)
            {
                Layer = notes,
                Color = color is { } c ? new AciColor(c) : AciColor.ByLayer
            });

        void Line(double x1, double y1, double x2, double y2, short color) =>
            doc.Entities.Add(new Line(new Vector2(x1, y1), new Vector2(x2, y2)) { Layer = notes, Color = new AciColor(color) });

        void Poly(short color, params Vector2[] points) =>
            doc.Entities.Add(new Polyline2D(points, true) { Layer = notes, Color = new AciColor(color) });

        Text("DxfToRevit drawing template", 0, 0, 300);
        Text("Units: millimetres. Draw on the layers below; this legend is on NOTES and is not imported.", 0, -450);
        Text("Rename or add layers by the same rules: WALL-<cm>, FLOOR-STRUCTURAL-<cm>, FLOOR-FINISH-<code>-<cm>.", 0, -700);

        // Layers: a sample stroke in the layer colour, the name and what goes on it.
        double y = -1300;
        Text("Layers", 0, y, 220);
        foreach (var (name, color, description) in Layers)
        {
            y -= 350;
            Line(0, y + 60, 600, y + 60, color);
            Text(name, 800, y, 150, color);
            Text(description, 5200, y);
        }

        // Blocks, drawn as plain lines: the shape, the insertion point and the attributes.
        y -= 900;
        Text("Blocks (insert them; edit with BEDIT)", 0, y, 220);
        y -= 1200;

        void OpeningPicture(double x, string name, bool hinge, string attributes)
        {
            Poly(3, new Vector2(x, y), new Vector2(x + 900, y), new Vector2(x + 900, y + 200), new Vector2(x, y + 200));
            if (hinge)
                doc.Entities.Add(new Circle(new Vector2(x, y), 45) { Layer = notes, Color = new AciColor(3) });
            Text(name, x, y + 400, 180, 3);
            Text(attributes, x, y - 350, 110);
        }

        OpeningPicture(0, "door", hinge: true, "TYPE, HEIGHT");
        OpeningPicture(2600, "window", hinge: true, "TYPE, HEIGHT, SILL_HEIGHT");
        OpeningPicture(5200, "opening", hinge: false, "TYPE, HEIGHT, SILL_HEIGHT");
        Poly(2, new Vector2(8000, y), new Vector2(7900, y + 150), new Vector2(8100, y + 150));
        Text("±0.00", 8150, y, 120, 2);
        Text("level", 7900, y + 400, 180, 2);
        Text("LEVEL (m): ±0.00, +0.30, -0.02", 7900, y - 350, 110);

        y -= 900;
        Text("Scale the opening blocks to width x wall thickness; the circle marks the hinge, on the face the leaf opens to.", 0, y, 110);
        Text("Heights in cm from the finished floor; a passage is an opening with SILL_HEIGHT 0.", 0, y - 250, 110);
        Text("A level mark sits inside the area it raises or lowers; the level written most often is the storey floor.", 0, y - 500, 110);

        doc.Save(path);
        Console.WriteLine($"Saved {Path.GetFullPath(path)}");
    }
}
