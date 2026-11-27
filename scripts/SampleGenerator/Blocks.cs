using netDxf;
using netDxf.Blocks;
using netDxf.Entities;

/// <summary>The blocks DxfToRevit reads, shared by the sample drawing and the template.</summary>
internal static class Blocks
{
    /// <summary>
    /// An opening block: a 1 x 1 rectangle (x along the wall, y across it) scaled to width x wall
    /// thickness, the hinge circle at the start, on the face y = 0 (the side the leaf opens to).
    /// </summary>
    public static Block Opening(string name, bool hinge, bool sill)
    {
        var block = new Block(name);
        block.Entities.Add(new Polyline2D(new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) }, true));
        if (hinge)
            block.Entities.Add(new Circle(new Vector2(0, 0), 0.05));
        block.AttributeDefinitions.Add(new AttributeDefinition("TYPE") { Prompt = "Type code", Height = 0.1 });
        block.AttributeDefinitions.Add(new AttributeDefinition("HEIGHT") { Prompt = "Height (cm)", Height = 0.1 });
        if (sill)
            block.AttributeDefinitions.Add(new AttributeDefinition("SILL_HEIGHT") { Prompt = "Sill height (cm)", Height = 0.1 });
        return block;
    }

    /// <summary>A level mark: a triangle pointing at the floor and a LEVEL attribute in metres.</summary>
    public static Block Level()
    {
        var block = new Block("level");
        block.Entities.Add(new Polyline2D(new[] { new Vector2(0, 0), new Vector2(-100, 150), new Vector2(100, 150) }, true));
        block.AttributeDefinitions.Add(new AttributeDefinition("LEVEL") { Prompt = "Level (m)", Height = 120, Position = new Vector3(150, 0, 0), Value = "±0.00" });
        return block;
    }
}
