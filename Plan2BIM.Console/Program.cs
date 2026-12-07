// Plan2BIM command line tool.
// Runs the centre line pipeline on a DXF or DWG file and writes the simulation DXF
// (WALL-CENTERLINE, WALL-SOLID and COLUMN-SIM layers). Services come from the
// dependency injection container (composition root: AddPlan2BIMCore).
//
// Usage: Plan2BIM.Console <input.dxf|input.dwg> [output.dxf]
// Exit code: 0 on success, 1 on a usage error or failure.

using Plan2BIM.Core.Composition;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Sources.Dwg;
using Plan2BIM.Sources.Dxf;
using Microsoft.Extensions.DependencyInjection;

if (args.Length < 1)
{
    Console.WriteLine("Usage: Plan2BIM.Console <input.dxf|input.dwg> [output.dxf]");
    Console.WriteLine("  Centerline + WALL-SOLID + COLUMN-SIM (DI composition root).");
    return 1;
}

string inputPath = args[0];
string? outputPath = args.Length >= 2 ? args[1] : null;

try
{
    var services = new ServiceCollection();
    services.AddSingleton(new DrawingReader(new DxfDrawingSource(), new DwgDrawingSource()));
    services.AddPlan2BIMCore();
    using ServiceProvider provider = services.BuildServiceProvider();

    var pipeline = provider.GetRequiredService<CenterLinePipeline>();
    AnalyzedDrawing drawing = pipeline.AnalyzeDrawing(inputPath);
    outputPath ??= DxfSimulationWriter.DefaultOutputPath(inputPath);
    new DxfSimulationWriter().Write(drawing, outputPath);
    CenterLinePipeline.Result result = drawing.Analysis;

    Console.WriteLine(result.Units.Describe() + ".");
    if (result.Units.Warning is string unitWarning)
        Console.WriteLine("Warning: " + unitWarning);
    Console.WriteLine($"Loaded {result.InputLineCount} lines ({result.WallLineCount} wall lines).");
    Console.WriteLine($"Found {result.PairCount} wall face pairs.");
    if (result.AmbiguityCount > 0)
    {
        Console.WriteLine($"Ambiguities: {result.AmbiguityCount}");
        foreach (string ambiguity in result.Ambiguities)
            Console.WriteLine($"  - {ambiguity}");
    }

    Console.WriteLine($"Centerlines after junctions: {result.CenterLineCountBeforeMerge}");
    Console.WriteLine($"Centerlines after collinear merge: {result.CenterLineCountAfterMerge}");
    Console.WriteLine($"Wall solids (closed footprints): {result.WallSolidCount}");
    Console.WriteLine($"Columns (closed polylines and circles on COLUMN*): {result.ColumnCount}");
    Console.WriteLine($"Written to: {outputPath}");
    return 0;
}
catch (Exception ex)
{
    Console.WriteLine($"Error: {ex.Message}");
    return 1;
}
