using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Floors;
using Plan2BIM.Core.Layers;
using Plan2BIM.Tests.Openings;
using netDxf;
using netDxf.Entities;
using netDxf.Tables;

namespace Plan2BIM.Tests.Layers;

/// <summary>
/// The layer map reads the user's layer names as Plan2BIM layers before the readers see the
/// drawing: the template drawn on other layer names, read with the map, gives what the template gives.
/// </summary>
public sealed class LayerMapTests
{
    private static readonly LayerMap UserMap = new(new[]
    {
        LayerMapRule.Create("A-WALL-{n}", "WALL-{n}"),
        LayerMapRule.Create("S-COLS*", "COLUMN"),
        LayerMapRule.Create("S-SLAB-{n}", "FLOOR-STRUCTURAL-{n}"),
        LayerMapRule.Create("A-FLOR-TILE", "FLOOR-FINISH-CERAMIC-1")
    });

    [Theory]
    [InlineData("A-WALL-{n}", "WALL-{n}", "a-wall-20", "WALL-20")]
    [InlineData("A-WALL-{n}", "WALL-{n}", " A-WALL-7 ", "WALL-7")]
    [InlineData("A-WALL-EXT", "WALL-25", "a-wall-ext", "WALL-25")]
    [InlineData("S-COLS*", "COLUMN", "S-COLS-CONC", "COLUMN")]
    [InlineData("*-Wall-{n}cm", "WALL-{n}", "Floor1-Wall-15cm", "WALL-15")]
    [InlineData("A-WALL-{n}", "WALL-20", "A-WALL-99", "WALL-20")]
    public void Rule_MatchesTheWholeName_AndCarriesTheNumber(string pattern, string target, string layer, string expected)
    {
        Assert.True(LayerMapRule.Create(pattern, target).TryMap(layer, out string? mapped));
        Assert.Equal(expected, mapped);
    }

    [Theory]
    [InlineData("A-WALL-{n}", "A-WALL-X")]
    [InlineData("A-WALL-{n}", "A-WALL-20-EXT")]
    [InlineData("A-WALL", "A-WALL-EXT")]
    [InlineData("A.WALL-{n}", "A-WALL-20")]   // a dot is a dot, not any character
    public void Rule_DoesNotMatchOtherNames(string pattern, string layer)
    {
        Assert.False(LayerMapRule.Create(pattern, "WALL-{n}".Contains("{n}") && pattern.Contains("{n}") ? "WALL-{n}" : "WALL-20").TryMap(layer, out _));
    }

    [Theory]
    [InlineData("", "WALL-20", "empty")]
    [InlineData("A-WALL", "", "no Plan2BIM layer")]
    [InlineData("A-WALL", "WALL-{n}", "has none to take it from")]
    [InlineData("D-{n}-{n}", "WALL-{n}", "more than one")]
    [InlineData("A-WALL*", "WALL-*", "cannot contain *")]
    public void Rule_InvalidRules_SayWhy(string pattern, string target, string reason)
    {
        Assert.False(LayerMapRule.TryCreate(pattern, target, out LayerMapRule? rule, out string? error));
        Assert.Null(rule);
        Assert.Contains(reason, error);
    }

    [Fact]
    public void Map_FirstMatchingRuleWins()
    {
        var map = new LayerMap(new[] { LayerMapRule.Create("A-WALL-EXT", "WALL-25"), LayerMapRule.Create("A-WALL*", "WALL-20") });

        Assert.True(map.TryMap("A-WALL-EXT", out string? first, out int firstRule));
        Assert.True(map.TryMap("A-WALL-INT", out string? second, out int secondRule));
        Assert.Equal(("WALL-25", 0), (first, firstRule));
        Assert.Equal(("WALL-20", 1), (second, secondRule));
        Assert.False(map.TryMap("A-FURN", out _, out int none));
        Assert.Equal(-1, none);
    }

    [Theory]
    [InlineData("WALL-12.5", true)]
    [InlineData("wall-20", true)]
    [InlineData("COLUMN", true)]
    [InlineData("FLOOR-STRUCTURAL-20", true)]
    [InlineData("FLOOR-FINISH-CERAMIC-1", true)]
    [InlineData("FLOOR-ZONE", true)]
    [InlineData("ROOM-SEPARATION", true)]
    [InlineData("WALL", false)]
    [InlineData("WALL-abc", false)]
    [InlineData("FLOOR-STRUCTURAL", false)]
    [InlineData("alcipan", false)]
    [InlineData("", false)]
    public void Targets_AreThePlan2BimLayersTheImportReads(string target, bool valid)
    {
        Assert.Equal(valid, LayerTargets.Problem(target) is null);
        Assert.All(LayerTargets.Suggestions, s => Assert.Null(LayerTargets.Problem(s)));
    }

    [Fact]
    public void Choices_ReplaceTheRulesForTheirLayers_AndKeepTheOthers()
    {
        var earlier = new LayerMap(new[]
        {
            LayerMapRule.Create("A-WALL-{n}", "WALL-{n}"),
            LayerMapRule.Create("gypsum*", "WALL-10"),
            LayerMapRule.Create("S-COLS", "COLUMN")
        });

        LayerMap map = earlier.WithChoices(new (string, string?)[]
        {
            ("alcipan", "WALL-12.5"),
            ("gypsumboard", "WALL-12.5"),
            ("S-COLS", null)
        });

        Assert.Equal(new[] { "alcipan -> WALL-12.5", "gypsumboard -> WALL-12.5", "A-WALL-{n} -> WALL-{n}" },
            map.Rules.Select(r => r.ToString()));
        Assert.True(map.TryMap("ALCIPAN", out string? target, out _));
        Assert.Equal("WALL-12.5", target);
        Assert.False(map.TryMap("S-COLS", out _, out _));
    }

    [Fact]
    public void File_WritesAndReadsTheRules_AndReportsBadLines()
    {
        string path = Path.Combine(Path.GetTempPath(), $"plan2bim-layers-{Guid.NewGuid():N}.txt");
        try
        {
            LayerMapFile.Write(path, UserMap);
            LayerMap read = LayerMapFile.Read(path, out IReadOnlyList<string> errors);
            Assert.Empty(errors);
            Assert.Equal(UserMap.Rules.Select(r => r.ToString()), read.Rules.Select(r => r.ToString()));
        }
        finally
        {
            File.Delete(path);
        }

        LayerMap partial = LayerMapFile.Parse(new StringReader("# comment\nLayer;ReadAs\nA-WALL-{n};WALL-{n}\nonly-one-field\nA-WALL;WALL-{n}\n"), out IReadOnlyList<string> problems);
        Assert.Single(partial.Rules);
        Assert.Equal(2, problems.Count);
        Assert.StartsWith("Line 4:", problems[0]);
        Assert.StartsWith("Line 5:", problems[1]);
    }

    [Fact]
    public void Template_OnUserLayerNames_ReadsLikeTheTemplate_WithTheMap()
    {
        // Both drawings are saved by netDxf, which drops the link of dynamic door blocks to their
        // definition: the baseline is the template saved the same way, without new layer names.
        string template = OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf");
        string original = Path.Combine(Path.GetTempPath(), $"plan2bim-template-{Guid.NewGuid():N}.dxf");
        string renamed = Path.Combine(Path.GetTempPath(), $"plan2bim-user-layers-{Guid.NewGuid():N}.dxf");
        try
        {
            Save(template, original, onUserLayers: false);
            Save(template, renamed, onUserLayers: true);
            var rules = LayerRules.Default with { Map = UserMap };

            AnalyzedDrawing expected = new CenterLinePipeline().AnalyzeDrawing(original);
            AnalyzedDrawing withoutMap = new CenterLinePipeline().AnalyzeDrawing(renamed);
            AnalyzedDrawing withMap = new CenterLinePipeline(Core.Openings.OpeningDefinitionRegistry.CreateDefault(), rules).AnalyzeDrawing(renamed);

            Assert.Empty(withoutMap.Analysis.WallSolids);
            Assert.Equal(Walls(expected), Walls(withMap));
            Assert.Equal(expected.Analysis.Columns.Count, withMap.Analysis.Columns.Count);
            Assert.Equal(expected.Analysis.Openings.Count, withMap.Analysis.Openings.Count);

            FloorReadResult floorsExpected = new FloorReader().Read(expected.Plan);
            FloorReadResult floorsMapped = new FloorReader().Read(withMap.Plan);
            Assert.Equal(floorsExpected.Slabs.Select(s => Math.Round(s.Boundary.Area)).Order(), floorsMapped.Slabs.Select(s => Math.Round(s.Boundary.Area)).Order());
            Assert.Equal(floorsExpected.Finishes.Select(f => Math.Round(f.Boundary.Area)).Order(), floorsMapped.Finishes.Select(f => Math.Round(f.Boundary.Area)).Order());

            // The summary sees which layers were read through the map, and NOTES stays unread.
            Assert.Contains(withMap.Analysis.MappedLayers, m => m is { Source: "A-WALL-20", Target: "WALL-20" });
            Assert.Contains(withMap.Analysis.MappedLayers, m => m is { Source: "S-COLS", Target: "COLUMN" });
            Assert.Equal(
                LayerReport.Unread(expected.Analysis.LayerContents, LayerRules.Default).Select(l => l.Layer),
                LayerReport.Unread(withMap.Analysis.LayerContents, rules).Select(l => l.Layer));
            Assert.Contains("NOTES", LayerReport.Unread(withMap.Analysis.LayerContents, rules).Select(l => l.Layer));
            Assert.Contains("A-WALL-20", LayerReport.Unread(withoutMap.Analysis.LayerContents, LayerRules.Default).Select(l => l.Layer));
            Assert.Equal(3, LayerReport.ByRule(withMap.Analysis.LayerContents, rules)[0].Count);   // A-WALL-10, -15, -20
        }
        finally
        {
            File.Delete(original);
            File.Delete(renamed);
        }
    }

    [Fact]
    public void LayerMapSample_WithItsMapFile_ReadsLikeTheTemplate()
    {
        // The sample is the template saved in AutoCAD on other layer names (duvar-15, gypsumboard,
        // dis_duvar); Samples/LayerMap.txt reads them as Plan2BIM layers.
        LayerMap map = LayerMapFile.Read(OpeningTestFixtures.TestDataPath("LayerMap.txt"), out IReadOnlyList<string> errors);
        Assert.Empty(errors);
        var rules = LayerRules.Default with { Map = map };

        AnalyzedDrawing template = new CenterLinePipeline().AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));
        AnalyzedDrawing sample = new CenterLinePipeline(Core.Openings.OpeningDefinitionRegistry.CreateDefault(), rules)
            .AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-LayerMapSample.dxf"));

        Assert.Equal(Walls(template), Walls(sample));
        Assert.Equal(template.Analysis.Openings.Count, sample.Analysis.Openings.Count);
        Assert.Equal(new[] { "NOTES" }, LayerReport.Unread(sample.Analysis.LayerContents, rules).Select(l => l.Layer));
        Assert.Equal(new[] { "dis_duvar", "duvar-15", "gypsumboard" },
            sample.Analysis.MappedLayers.Select(m => m.Source).Order(StringComparer.OrdinalIgnoreCase));
    }

    [Fact]
    public void Template_OnlyItsNotesAreUnread_DoorBlocksCountAsRead()
    {
        AnalyzedDrawing drawing = new CenterLinePipeline().AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));

        Assert.Equal(new[] { "NOTES" }, LayerReport.Unread(drawing.Analysis.LayerContents, LayerRules.Default).Select(l => l.Layer));
        Assert.Empty(drawing.Analysis.MappedLayers);
    }

    [Fact]
    public void Map_DoesNotRenameLayersPlan2BimReads()
    {
        // A rule that would also match WALL-20 leaves it alone: it is already a Plan2BIM layer.
        var rules = LayerRules.Default with { Map = new LayerMap(new[] { LayerMapRule.Create("*", "WALL-10") }) };
        AnalyzedDrawing drawing = new CenterLinePipeline(Core.Openings.OpeningDefinitionRegistry.CreateDefault(), rules)
            .AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));

        Assert.DoesNotContain(drawing.Analysis.MappedLayers, m => m.Source.StartsWith("WALL-", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(drawing.Analysis.MappedLayers, m => m.Source == "NOTES");
    }

    [Fact]
    public void NotRead_LeavesTheLayerOut_AndIsKeptInTheFile()
    {
        // NOTES left out on purpose: nothing is moved, it stays unread, and the rule is saved.
        LayerMap map = LayerMap.Empty.WithChoices(new[] { ("NOTES", (string?)LayerMapRule.NotReadTarget) });
        var rules = LayerRules.Default with { Map = map };
        AnalyzedDrawing drawing = new CenterLinePipeline(Core.Openings.OpeningDefinitionRegistry.CreateDefault(), rules)
            .AnalyzeDrawing(OpeningTestFixtures.TestDataPath("Plan2BIM-Template.dxf"));

        Assert.True(Assert.Single(map.Rules).IsNotRead);
        Assert.Null(LayerTargets.Problem(LayerMapRule.NotReadTarget));
        Assert.Empty(drawing.Analysis.MappedLayers);
        Assert.Equal(new[] { "NOTES" }, LayerReport.Unread(drawing.Analysis.LayerContents, rules).Select(l => l.Layer));

        string path = Path.Combine(Path.GetTempPath(), $"plan2bim-notread-{Guid.NewGuid():N}.txt");
        try
        {
            LayerMapFile.Write(path, map);
            LayerMap read = LayerMapFile.Read(path, out IReadOnlyList<string> errors);
            Assert.Empty(errors);
            Assert.True(read.TryMap("notes", out string? target, out _));
            Assert.Equal(LayerMapRule.NotReadTarget, target);
        }
        finally
        {
            File.Delete(path);
        }
    }

    /// <summary>Saves the template, with its walls, columns, slabs and one finish on the user's layer names when asked.</summary>
    private static void Save(string source, string target, bool onUserLayers)
    {
        DxfDocument document = DxfDocument.Load(source);
        foreach (EntityObject entity in onUserLayers ? document.Entities.All.ToList() : new List<EntityObject>())
        {
            string name = entity.Layer.Name;
            string? renamed =
                name.StartsWith("WALL-", StringComparison.OrdinalIgnoreCase) ? "A-WALL-" + name["WALL-".Length..]
                : name.Equals("COLUMN", StringComparison.OrdinalIgnoreCase) ? "S-COLS"
                : name.StartsWith("FLOOR-STRUCTURAL-", StringComparison.OrdinalIgnoreCase) ? "S-SLAB-" + name["FLOOR-STRUCTURAL-".Length..]
                : name.Equals("FLOOR-FINISH-CERAMIC-1", StringComparison.OrdinalIgnoreCase) ? "A-FLOR-TILE"
                : null;
            if (renamed is not null)
                entity.Layer = document.Layers.Contains(renamed) ? document.Layers[renamed] : document.Layers.Add(new Layer(renamed));
        }

        document.Save(target);
    }

    /// <summary>Walls as thickness and end points; the order of the ends does not matter (it follows the order of the entities in the file).</summary>
    private static List<string> Walls(AnalyzedDrawing drawing) =>
        drawing.Analysis.WallSolids
            .Select(w => $"{w.ThicknessMm:F0} " + string.Join(" ", new[] { w.CenterLine.Start, w.CenterLine.End }
                .Select(p => $"{Math.Round(p.X)},{Math.Round(p.Y)}").Order()))
            .Order()
            .ToList();
}
