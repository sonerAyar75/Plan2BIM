
using Plan2BIM.Core.Geometry;
using Plan2BIM.Core.Walls;

namespace Plan2BIM.Tests.Walls;

/// <summary>
/// Creating WallModels from face pairs.
/// </summary>
public class WallModelManagerTests
{
    /// <summary>
    /// CreateFromFacePair_DifferentLengthFaces_CreatesCorrectWall: Model creation.
    /// </summary>
    [Fact]
    public void CreateFromFacePair_DifferentLengthFaces_CreatesCorrectWall()
    {
        // Arrange
        var faceA = new LineSegment2D(
            new Vector2(0, 0),
            new Vector2(1000, 0));

        var faceB = new LineSegment2D(
            new Vector2(200, 200),
            new Vector2(800, 200));

        var facePair = new WallFacePair(
            faceA,
            faceB,
            "WALL-20",
            200,
            "A1",
            "B1");

        var manager = new WallModelManager();

        // Act
        WallModel wall = manager.CreateFromFacePair(
            "W001",
            facePair);

        // Assert
        Assert.Equal("W001", wall.Id);
        Assert.Equal("WALL-20", wall.SourceLayer);
        Assert.Equal(200, wall.ThicknessMm);

        Assert.NotNull(wall.CenterLine);
        Assert.NotNull(wall.FaceA);
        Assert.NotNull(wall.FaceB);

        Assert.Equal(
            new Vector2(200, 100),
            wall.CenterLine!.Start);

        Assert.Equal(
            new Vector2(800, 100),
            wall.CenterLine.End);

        Assert.Equal(600, wall.CenterLine.Length, 6);
    }

    /// <summary>
    /// CreateFromFacePair_ReversedFaceDirection_CreatesCorrectWall: Model creation.
    /// </summary>
    [Fact]
    public void CreateFromFacePair_ReversedFaceDirection_CreatesCorrectWall()
    {
        // Arrange
        var faceA = new LineSegment2D(
            new Vector2(0, 0),
            new Vector2(1000, 0));

        var faceB = new LineSegment2D(
            new Vector2(800, 200),
            new Vector2(200, 200));

        var facePair = new WallFacePair(
            faceA,
            faceB,
            "WALL-20",
            200,
            "A1",
            "B1");

        var manager = new WallModelManager();

        // Act
        WallModel wall = manager.CreateFromFacePair(
            "W002",
            facePair);

        // Assert
        Assert.NotNull(wall.CenterLine);

        Assert.Equal(
            new Vector2(200, 100),
            wall.CenterLine!.Start);

        Assert.Equal(
            new Vector2(800, 100),
            wall.CenterLine.End);

        Assert.Equal(600, wall.CenterLine.Length, 6);
    }


    /// <summary>
    /// CreateFromFacePair_PreservesWallFacesAndMetadata: Model creation.
    /// </summary>
    [Fact]
    public void CreateFromFacePair_PreservesWallFacesAndMetadata()
    {
        var faceA = new LineSegment2D(
            new Vector2(0, 0),
            new Vector2(1000, 0));

        var faceB = new LineSegment2D(
            new Vector2(200, 200),
            new Vector2(800, 200));

        var facePair = new WallFacePair(
            faceA,
            faceB,
            "WALL-20",
            200,
            "A1",
            "B1");

        var manager = new WallModelManager();

        WallModel wall = manager.CreateFromFacePair(
            "W003",
            facePair);

        Assert.NotNull(wall.FaceA);
        Assert.NotNull(wall.FaceB);

        Assert.Equal(200, wall.FaceA!.Start.X, 6);
        Assert.Equal(800, wall.FaceA.End.X, 6);

        Assert.Equal(200, wall.FaceB!.Start.X, 6);
        Assert.Equal(800, wall.FaceB.End.X, 6);
        Assert.NotNull(wall.FaceB);

        Assert.Equal(200, wall.FaceB!.Start.X, 6);
        Assert.Equal(200, wall.FaceB.Start.Y, 6);

        Assert.Equal(800, wall.FaceB.End.X, 6);
        Assert.Equal(200, wall.FaceB.End.Y, 6);

        Assert.Equal("W003", wall.Id);
        Assert.Equal("WALL-20", wall.SourceLayer);
        Assert.Equal(200, wall.ThicknessMm);

        Assert.NotNull(wall.FaceA);
        Assert.NotNull(wall.FaceB);
        Assert.NotNull(wall.CenterLine);

        Assert.Equal(600, wall.FaceA!.Length, 6);
        Assert.Equal(600, wall.FaceB!.Length, 6);
        Assert.Equal(600, wall.CenterLine!.Length, 6);
    }

}

