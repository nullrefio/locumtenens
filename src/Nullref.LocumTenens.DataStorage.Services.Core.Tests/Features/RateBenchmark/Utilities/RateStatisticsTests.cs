namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.RateBenchmark.Utilities;

/// <summary>The arithmetic behind Rate Benchmarks: a posting's one value, percentiles, the cells, and the band edges.</summary>
public class RateStatisticsTests
{
    [Fact]
    public void PostingValue_ABand_IsItsMidpoint()
    {
        Assert.Equal(3000m, RateStatistics.PostingValue(2500m, 3500m));
    }

    [Fact]
    public void PostingValue_ASingleFigure_IsThatFigure()
    {
        Assert.Equal(325m, RateStatistics.PostingValue(325m, null));
    }

    [Fact]
    public void PostingValue_RoundsAHalfCentUp_ToCents()
    {
        // (100 + 100.03) / 2 = 100.015, which is not a whole number of cents.
        Assert.Equal(100.02m, RateStatistics.PostingValue(100m, 100.03m));
    }

    [Theory]
    [InlineData(0.00, 10)]
    [InlineData(0.25, 20)]
    [InlineData(0.50, 30)]
    [InlineData(0.75, 40)]
    [InlineData(1.00, 50)]
    public void Percentile_OnAnExactRank_ReturnsTheValueAtThatRank(double fraction, int expected)
    {
        decimal[] values = [10, 20, 30, 40, 50];

        Assert.Equal(expected, RateStatistics.Percentile(values, fraction));
    }

    [Fact]
    public void Percentile_BetweenRanks_Interpolates()
    {
        decimal[] values = [10, 20, 30, 40];

        // Rank 0.25 * 3 = 0.75, so three quarters of the way from 10 to 20.
        Assert.Equal(17.5m, RateStatistics.Percentile(values, 0.25));
    }

    [Fact]
    public void Percentile_OfOneValue_IsThatValue()
    {
        Assert.Equal(42m, RateStatistics.Percentile([42m], 0.75));
    }

    [Fact]
    public void Percentile_OfNothing_Throws()
    {
        Assert.Throws<ArgumentException>(() => RateStatistics.Percentile([], 0.5));
    }

    [Theory]
    [InlineData(99.99, RateBandConstants.Low)]
    [InlineData(100, RateBandConstants.Typical)]
    [InlineData(150, RateBandConstants.Typical)]
    [InlineData(200, RateBandConstants.Typical)]
    [InlineData(200.01, RateBandConstants.High)]
    public void Band_TheBoundariesThemselvesAreTypical(double rate, RateBandConstants expected)
    {
        Assert.Equal(expected, RateStatistics.Band((decimal)rate, 100m, 200m));
    }

    [Fact]
    public void ComputeCells_EveryAxisCombinationIsRolledUp()
    {
        var discipline = Guid.NewGuid();
        var specialty = Guid.NewGuid();
        var state = Guid.NewGuid();
        var facts = Enumerable.Range(1, 5)
            .Select(i => new PostingRateFact(discipline, specialty, state, CompUnitConstants.Week, i * 100m))
            .ToList();

        var cells = RateStatistics.ComputeCells(facts, minimumPostings: 5);

        // Three axes, each kept or rolled up: eight cells for one unit.
        Assert.Equal(8, cells.Count);
        Assert.All(cells, x => Assert.Equal(5, x.PostingCount));
        Assert.Contains(cells, x => x.DisciplineId == null && x.SpecialtyId == null && x.StateId == null);
        Assert.Contains(cells, x => x.DisciplineId == discipline && x.SpecialtyId == specialty && x.StateId == state);
    }

    [Fact]
    public void ComputeCells_ACellUnderTheMinimum_IsNotWritten()
    {
        var discipline = Guid.NewGuid();
        var specialty = Guid.NewGuid();
        var state = Guid.NewGuid();
        var facts = Enumerable.Range(1, 4)
            .Select(i => new PostingRateFact(discipline, specialty, state, CompUnitConstants.Hour, i * 10m))
            .ToList();

        Assert.Empty(RateStatistics.ComputeCells(facts, minimumPostings: 5));
    }

    [Fact]
    public void ComputeCells_UnitsAreNeverMixed()
    {
        var discipline = Guid.NewGuid();
        var specialty = Guid.NewGuid();
        var state = Guid.NewGuid();
        var hourly = Enumerable.Range(0, 5).Select(_ => new PostingRateFact(discipline, specialty, state, CompUnitConstants.Hour, 100m));
        var weekly = Enumerable.Range(0, 5).Select(_ => new PostingRateFact(discipline, specialty, state, CompUnitConstants.Week, 4000m));

        var cells = RateStatistics.ComputeCells(hourly.Concat(weekly), minimumPostings: 5);

        Assert.All(cells.Where(x => x.Unit == CompUnitConstants.Hour), x => Assert.Equal(100m, x.Median));
        Assert.All(cells.Where(x => x.Unit == CompUnitConstants.Week), x => Assert.Equal(4000m, x.Median));
        Assert.All(cells, x => Assert.Equal(5, x.PostingCount));
    }
}
