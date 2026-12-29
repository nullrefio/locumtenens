using Nullref.LocumTenens.MockData;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>Seeded pay scaled by the state's BLS wage ratio (D5b): arithmetic over the embedded wage file, never a random draw.</summary>
public class SeededPayScalingTests
{
    [Fact]
    public void SeededPayFactor_ForAnUnmappedCredential_IsOne()
    {
        var (factor, _, soc) = MockDataSeeder.SeededPayFactor("TX", "BCBA", "behavior-analysis");

        Assert.Equal(1m, factor);
        Assert.Null(soc);
    }

    [Theory]
    [InlineData("TX", "NP", "family-practice")]
    [InlineData("MS", "NP", "family-practice")]
    [InlineData("CA", "PA", "orthopedic-surgery")]
    [InlineData("WV", "Physician", "psychiatry")]
    public void SeededPayFactor_IsAlwaysWithinTheClamp(string state, string discipline, string specialty)
    {
        var (factor, _, soc) = MockDataSeeder.SeededPayFactor(state, discipline, specialty);

        Assert.NotNull(soc);
        Assert.InRange(factor, 0.85m, 1.20m);
    }

    [Fact]
    public void SeededPayFactor_ARealStateRatio_IsTheStateMedianOverTheNationalOne()
    {
        // Whichever state publishes an NP median, the factor is that median over the national one (clamped).
        var (caFactor, caFallback, _) = MockDataSeeder.SeededPayFactor("CA", "NP", "family-practice");
        var (msFactor, msFallback, _) = MockDataSeeder.SeededPayFactor("MS", "NP", "family-practice");

        Assert.False(caFallback);
        Assert.False(msFallback);
        Assert.True(caFactor > msFactor, "California NPs are paid more than Mississippi NPs.");
        Assert.True(caFactor > 1m);
        Assert.True(msFactor < 1m);
    }

    [Fact]
    public void ScaleSeededPay_KeepsTheUnitRounding_AndTheBandTopAboveTheRate()
    {
        var (value, max) = MockDataSeeder.ScaleSeededPay(CompUnitConstants.Week, 4000m, 4200m, "CA", "NP", "family-practice");

        Assert.Equal(0m, value % 100m);
        Assert.Equal(0m, max!.Value % 100m);
        Assert.True(max > value);

        var (yearly, _) = MockDataSeeder.ScaleSeededPay(CompUnitConstants.Year, 165000m, null, "CA", "NP", "family-practice");
        Assert.Equal(0m, yearly % 5000m);
    }

    [Fact]
    public void ScaleSeededPay_ForAnUnmappedCredential_LeavesThePayAlone()
    {
        var (value, max) = MockDataSeeder.ScaleSeededPay(CompUnitConstants.Hour, 63m, 70m, "TX", "BCBA", "behavior-analysis");

        Assert.Equal(63m, value);
        Assert.Equal(70m, max);
    }
}
