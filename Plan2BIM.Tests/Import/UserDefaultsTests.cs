using Plan2BIM.Core.Columns;
using Plan2BIM.Core.Drawings;
using Plan2BIM.Core.Import;

namespace Plan2BIM.Tests.Import;

/// <summary>The user's defaults file: written and read back, missing, or damaged.</summary>
public sealed class UserDefaultsTests
{
    [Fact]
    public void WriteThenRead_KeepsEveryChoice()
    {
        string folder = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Defaults_{Guid.NewGuid():N}");
        string path = Path.Combine(folder, "UserDefaults.json");
        var defaults = new UserDefaults
        {
            Unit = DrawingUnit.Centimetres,
            UnconnectedHeightMm = 2800,
            SkipExisting = false,
            ExcludedCategories = new[] { "floors.finishes", "walls" },
            UserLayerMapPath = @"C:\Maps\User.csv",
            CircularColumns = CircularColumnMode.SquareFallback,
            CircularColumnType = "Round::300",
            SquareColumnType = "Square::300x300",
            IncludeFreeformColumns = false,
            FreeformColumnsAsFamily = false,
            DoorHeightCm = 220,
            WindowHeightCm = 140,
            WindowSillCm = 90,
            EmptyOpeningHeightCm = 230,
            OpeningTypeMapPath = @"C:\Maps\Doors.csv",
            DefaultDoorType = "Single::90x210",
            DefaultWindowType = "Fixed::120x140",
            SlabType = "Floor::Concrete 200",
            BuildUpDepthCm = 12,
            MinScreedCm = 4,
            UseRoomLabels = false,
            CreateThresholds = false,
            ThresholdCode = "MRB",
            ThresholdThicknessCm = 3
        };

        try
        {
            defaults.Write(path);
            UserDefaults read = UserDefaults.Read(path, out string? error);

            Assert.Null(error);
            Assert.Equal(defaults with { ExcludedCategories = read.ExcludedCategories }, read);
            Assert.Equal(defaults.ExcludedCategories, read.ExcludedCategories);
        }
        finally
        {
            if (Directory.Exists(folder))
                Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Read_MissingFile_GivesTheBuiltInDefaultsWithoutAnError()
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Missing_{Guid.NewGuid():N}.json");

        UserDefaults read = UserDefaults.Read(path, out string? error);

        Assert.Null(error);
        Assert.Equal(new UserDefaults() with { ExcludedCategories = read.ExcludedCategories }, read);
        Assert.Empty(read.ExcludedCategories);
        Assert.Equal(3000, read.UnconnectedHeightMm);
    }

    [Fact]
    public void Read_DamagedFile_GivesTheBuiltInDefaultsAndSaysWhy()
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Damaged_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ \"UnconnectedHeightMm\": ");
        try
        {
            UserDefaults read = UserDefaults.Read(path, out string? error);

            Assert.NotNull(error);
            Assert.Equal(3000, read.UnconnectedHeightMm);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Read_OlderFileWithoutNewChoices_KeepsTheirBuiltInDefaults()
    {
        string path = Path.Combine(Path.GetTempPath(), $"Plan2BIM_Older_{Guid.NewGuid():N}.json");
        File.WriteAllText(path, "{ \"UnconnectedHeightMm\": 2500 }");
        try
        {
            UserDefaults read = UserDefaults.Read(path, out string? error);

            Assert.Null(error);
            Assert.Equal(2500, read.UnconnectedHeightMm);
            Assert.True(read.SkipExisting);
            Assert.Equal(CircularColumnMode.CircularFamily, read.CircularColumns);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
