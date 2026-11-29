using DxfToRevit.Revit.Floors;

namespace DxfToRevit.Revit.Tests.Mapping;

/// <summary>Rooms placed by the import are numbered by storey: 101, 102, ... on the first storey.</summary>
public sealed class StoreyRoomNumberingTests
{
    private static readonly double[] Levels = { -3000, 0, 3500, 7000 };

    [Theory]
    [InlineData(0, "1")]
    [InlineData(3500, "2")]
    [InlineData(7000, "3")]
    [InlineData(-3000, "B1")]
    [InlineData(-6000, "B2")]
    public void StoreyPrefix_ByElevation_BasementsBelowZero(double elevation, string prefix) =>
        Assert.Equal(prefix, StoreyRoomNumbering.StoreyPrefix(Levels.Append(-6000), elevation));

    [Fact]
    public void Numbers_ReadingOrder_TopRowFirst_LeftToRight_UsedNumbersSkipped()
    {
        (double X, double Y)[] positions =
        {
            (5000, 1000),   // bottom row, right
            (1000, 8000),   // top row, left
            (6000, 8200),   // top row, right
            (1000, 1200)    // bottom row, left
        };

        IReadOnlyList<string> numbers = StoreyRoomNumbering.Numbers("1", positions, new[] { "102", "", "B101" });

        Assert.Equal(new[] { "105", "101", "103", "104" }, numbers);
    }
}
