
using Plan2BIM.Core.Pipeline;
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Walls;

namespace Plan2BIM.Tests.Walls;

/// <summary>
/// Single line layer → wall/thickness classification.
/// </summary>
public sealed class LineClassifierTests
{
    private static PlanLineModel CreateLine(string layerName)
    {
        var geometry = new LineSegment2D(
            new Vector2(0, 0),
            new Vector2(1000, 0));

        return new PlanLineModel(geometry, layerName, "TEST001");
    }

    /// <summary>
    /// Classify_WallLayerWithKnownThickness_ReturnsThickness: Layer/thickness resolution.
    /// </summary>
    [Fact]
    public void Classify_WallLayerWithKnownThickness_ReturnsThickness()
    {
        var classifier = new LineClassifier();
        var line = CreateLine("WALL-20");

        ClassifiedLine result = classifier.Classify(line);

        Assert.True(result.IsWallLayer);
        Assert.Equal(200.0, result.WallThicknessMm);
        Assert.Equal("WALL-20", result.SourceLayer);
    }

    /// <summary>
    /// Classify_WallLayerWithoutThickness_KeepsThicknessUnknown: Layer/thickness resolution.
    /// </summary>
    [Fact]
    public void Classify_WallLayerWithoutThickness_KeepsThicknessUnknown()
    {
        var classifier = new LineClassifier();
        var line = CreateLine("wall");

        ClassifiedLine result = classifier.Classify(line);

        Assert.True(result.IsWallLayer);
        Assert.Null(result.WallThicknessMm);
    }

    /// <summary>
    /// Classify_NonWallLayer_ReturnsNonWall: Layer/thickness resolution.
    /// </summary>
    [Fact]
    public void Classify_NonWallLayer_ReturnsNonWall()
    {
        var classifier = new LineClassifier();
        var line = CreateLine("COLUMN");

        ClassifiedLine result = classifier.Classify(line);

        Assert.False(result.IsWallLayer);
        Assert.Null(result.WallThicknessMm);
    }

    /// <summary>
    /// Classify_NullInput_ThrowsArgumentNullException: Null argument → exception.
    /// </summary>
    [Fact]
    public void Classify_NullInput_ThrowsArgumentNullException()
    {
        var classifier = new LineClassifier();

        Assert.Throws<ArgumentNullException>(
            () => classifier.Classify(null!));
    }

    /// <summary>
    /// Classify_LayerStartingWithWallButNotWallConvention_ReturnsNonWall: Layer/thickness resolution.
    /// </summary>
    [Theory]
    [InlineData("WALLPAPER")]
    [InlineData("WALLS")]
    public void Classify_LayerStartingWithWallButNotWallConvention_ReturnsNonWall(
        string layerName)
    {
        var classifier = new LineClassifier();
        var line = CreateLine(layerName);

        ClassifiedLine result = classifier.Classify(line);

        Assert.False(result.IsWallLayer);
        Assert.Null(result.WallThicknessMm);
    }
}

