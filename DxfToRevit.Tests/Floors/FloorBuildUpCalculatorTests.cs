using DxfToRevit.Core.Floors;

namespace DxfToRevit.Tests.Floors;

/// <summary>Storey build-up: the screed takes up what the finish leaves.</summary>
public sealed class FloorBuildUpCalculatorTests
{
    [Fact]
    public void ForFinish_ScreedIsBuildUpLessFinish()
    {
        var calculator = new FloorBuildUpCalculator(70);

        FloorBuildUp carpet = calculator.ForFinish(20);
        FloorBuildUp ceramic = calculator.ForFinish(10);

        Assert.Equal(50, carpet.ScreedThicknessMm, 6);
        Assert.Equal(60, ceramic.ScreedThicknessMm, 6);
        Assert.Equal(70, carpet.TotalThicknessMm, 6);
        Assert.Equal(70, ceramic.TotalThicknessMm, 6);
        Assert.Equal(-70, calculator.SlabTopOffsetMm, 6);
        Assert.Equal(0, calculator.FinishTopOffsetMm, 6);
    }

    [Fact]
    public void ForFinish_ThickerThanBuildUp_DoesNotFit()
    {
        FloorBuildUp buildUp = new FloorBuildUpCalculator(70).ForFinish(80);

        Assert.False(buildUp.Fits);
        Assert.False(buildUp.HasScreed);
    }

    [Fact]
    public void ForFinish_EqualToBuildUp_FitsWithoutScreed()
    {
        var calculator = new FloorBuildUpCalculator(70);
        FloorBuildUp buildUp = calculator.ForFinish(70);

        Assert.True(buildUp.Fits);
        Assert.False(buildUp.HasScreed);
        Assert.True(calculator.IsScreedTooThin(buildUp));
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(40, false)]
    [InlineData(45, true)]
    public void IsScreedTooThin_BelowMinimum(double finishMm, bool expected)
    {
        var calculator = new FloorBuildUpCalculator(70, minScreedMm: 30);

        Assert.Equal(expected, calculator.IsScreedTooThin(calculator.ForFinish(finishMm)));
    }

    [Fact]
    public void Constructor_NegativeBuildUp_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new FloorBuildUpCalculator(-1));
    }
}
