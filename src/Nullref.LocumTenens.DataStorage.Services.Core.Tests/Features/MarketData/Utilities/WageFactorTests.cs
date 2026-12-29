using Nullref.LocumTenens.Infrastructure;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Utilities;

/// <summary>The state wage factor that scales seeded pay (D5b): the ratio, the clamp, the fallback and the rounding.</summary>
public class WageFactorTests
{
    [Fact]
    public void Compute_IsTheStateMedianOverTheNationalMedian()
    {
        var (factor, usedFallback) = WageFactor.Compute(110m, 100m, 50m, 40m);

        Assert.Equal(1.10m, factor);
        Assert.False(usedFallback);
    }

    [Theory]
    [InlineData(50, 100, 0.85)]    // a state at half the national median is held at the floor
    [InlineData(84, 100, 0.85)]
    [InlineData(85, 100, 0.85)]
    [InlineData(120, 100, 1.20)]
    [InlineData(121, 100, 1.20)]
    [InlineData(250, 100, 1.20)]   // and one at two and a half times at the ceiling
    [InlineData(100, 100, 1.00)]
    public void Compute_IsClampedToTheFloorAndTheCeiling(int state, int national, double expected)
    {
        var (factor, usedFallback) = WageFactor.Compute(state, national, null, null);

        Assert.Equal((decimal)expected, factor);
        Assert.False(usedFallback);
    }

    [Fact]
    public void Compute_WhenTheStateMedianIsNotPublished_UsesTheAllPractitionersRatio()
    {
        var (factor, usedFallback) = WageFactor.Compute(null, 188.22m, 44m, 40m);

        Assert.Equal(1.10m, factor);
        Assert.True(usedFallback);
    }

    [Fact]
    public void Compute_TheFallbackIsClampedToo()
    {
        Assert.Equal(1.20m, WageFactor.Compute(null, 100m, 80m, 40m).Factor);
        Assert.Equal(0.85m, WageFactor.Compute(null, 100m, 20m, 40m).Factor);
    }

    [Theory]
    [InlineData(null, 100, null, null)]
    [InlineData(null, null, 40, 40)]   // an unpublished national median cannot anchor a ratio either
    [InlineData(0, 100, 0, 40)]        // a zero is not a published wage
    public void Compute_WithNothingToGoOn_IsOne(int? state, int? national, int? fallbackState, int? fallbackNational)
    {
        var (factor, usedFallback) = WageFactor.Compute(state, national, fallbackState, fallbackNational);

        Assert.Equal(1m, factor);
        Assert.True(usedFallback);
    }

    [Theory]
    [InlineData(4000, 1.08, 100, 4300)]      // weekly: nearest $100
    [InlineData(4000, 0.85, 100, 3400)]
    [InlineData(165000, 1.08, 5000, 180000)] // annual: nearest $5,000 (178,200 rounds up)
    [InlineData(150000, 0.85, 5000, 130000)] // 127,500 sits on the midpoint and rounds away from zero
    [InlineData(1300, 1.1, 50, 1450)]        // daily: nearest $50 (1,430)
    [InlineData(188, 1.2, 1, 226)]           // hourly: whole dollars (225.6)
    public void Scale_KeepsTheUnitsOwnRounding(int value, double factor, int step, int expected)
    {
        Assert.Equal(expected, WageFactor.Scale(value, (decimal)factor, step));
    }

    [Fact]
    public void Scale_NeverFallsBelowOneStep()
    {
        Assert.Equal(100m, WageFactor.Scale(10m, 0.85m, 100));
    }

    [Theory]
    [InlineData("Hour", 1)]
    [InlineData("Day", 50)]
    [InlineData("Week", 100)]
    [InlineData("Year", 5000)]
    public void StepFor_IsTheStepTheSeederDrawsIn(string unit, int step)
    {
        Assert.Equal(step, WageFactor.StepFor(unit));
    }
}
