using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.RateBenchmark.Services;

/// <summary>
/// The daily aggregate: which postings count, what each contributes, and what is written. The
/// arithmetic itself is in <c>RateStatisticsTests</c>; these prove the service feeds it the right
/// postings and stores what comes back.
/// </summary>
public class RateSnapshotServiceTests : RateBenchmarkTestBase
{
    private static readonly DateTime Day = new(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc);

    private readonly RateSnapshotService _sut;

    public RateSnapshotServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<RateSnapshotService>(Settings);
    }

    private DbEntity.PayRateSnapshot? CellFor(
        DbEntity.Specialty? specialty, DbEntity.State? state, CompUnitConstants unit, DbEntity.Discipline? discipline = null)
    {
        var specialtyId = specialty?.Id;
        var stateId = state?.Id;
        var disciplineId = discipline?.Id;

        return context.PayRateSnapshot.AsNoTracking().FirstOrDefault(x =>
            x.SnapshotDate == Day
            && x.SpecialtyId == specialtyId
            && x.StateId == stateId
            && x.DisciplineId == disciplineId
            && x.CompUnit == unit);
    }

    [Fact]
    public async Task ComputeSnapshot_ABandedPosting_ContributesItsMidpoint()
    {
        // Arrange
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Week, low: 2500m, high: 3500m);

        // Act
        await _sut.ComputeSnapshot(Day);

        // Assert
        var cell = CellFor(SpecialtyA, Ohio, CompUnitConstants.Week);
        Assert.NotNull(cell);
        Assert.Equal(5, cell.PostingCount);
        Assert.Equal(3000m, cell.Median);
    }

    [Fact]
    public async Task ComputeSnapshot_UnitsAreNeverMixedInACell()
    {
        // Arrange
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Week, low: 4000m);

        // Act
        await _sut.ComputeSnapshot(Day);

        // Assert
        Assert.Equal(100m, CellFor(SpecialtyA, Ohio, CompUnitConstants.Hour)!.Median);
        Assert.Equal(4000m, CellFor(SpecialtyA, Ohio, CompUnitConstants.Week)!.Median);
        Assert.All(context.PayRateSnapshot.AsNoTracking().ToList(), x => Assert.Equal(5, x.PostingCount));
    }

    [Fact]
    public async Task ComputeSnapshot_ClosedUnpublishedInactiveAndDeletedPostings_AreExcluded()
    {
        // Arrange: five that count and one of every kind that must not.
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);
        var excluded = AddPostings(4, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 900m);
        var tracked = context.Job.Where(x => excluded.Select(e => e.Id).Contains(x.Id)).ToList();
        tracked[0].Status = JobStatusConstants.Closed;
        tracked[1].Status = JobStatusConstants.Draft;
        tracked[2].IsActive = false;
        tracked[3].IsDeleted = true;
        context.SaveChanges();

        // Act
        await _sut.ComputeSnapshot(Day);

        // Assert
        var cell = CellFor(SpecialtyA, Ohio, CompUnitConstants.Hour);
        Assert.NotNull(cell);
        Assert.Equal(5, cell.PostingCount);
        Assert.Equal(100m, cell.P75);
    }

    [Fact]
    public async Task ComputeSnapshot_ACellUnderTheMinimum_IsNotWritten()
    {
        // Arrange
        AddPostings(4, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);

        // Act
        var written = await _sut.ComputeSnapshot(Day);

        // Assert
        Assert.Equal(0, written);
        Assert.Empty(context.PayRateSnapshot.AsNoTracking().ToList());
    }

    [Fact]
    public async Task ComputeSnapshot_RunningADateTwice_ReplacesItAndDoesNotDuplicate()
    {
        // Arrange
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);
        var first = await _sut.ComputeSnapshot(Day);

        // Act
        var second = await _sut.ComputeSnapshot(Day);

        // Assert
        Assert.Equal(first, second);
        Assert.Equal(first, context.PayRateSnapshot.AsNoTracking().Count(x => x.SnapshotDate == Day));
    }

    [Fact]
    public async Task ComputeSnapshot_ADayItIsRunForTwiceWithChangedPostings_ReflectsTheLatest()
    {
        // Arrange
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);
        await _sut.ComputeSnapshot(Day);
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 200m);

        // Act
        await _sut.ComputeSnapshot(Day);

        // Assert
        var cell = CellFor(SpecialtyA, Ohio, CompUnitConstants.Hour);
        Assert.Equal(10, cell!.PostingCount);
        Assert.Equal(150m, cell.Median);
    }

    [Fact]
    public async Task ComputeSnapshot_ADifferentDate_LeavesEarlierDaysAlone()
    {
        // Arrange
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);
        await _sut.ComputeSnapshot(Day.AddDays(-7));

        // Act
        await _sut.ComputeSnapshot(Day);

        // Assert
        Assert.True(context.PayRateSnapshot.AsNoTracking().Any(x => x.SnapshotDate == Day.AddDays(-7)));
        Assert.True(context.PayRateSnapshot.AsNoTracking().Any(x => x.SnapshotDate == Day));
    }

    [Fact]
    public async Task ComputeSnapshot_RollUpCellsMatchTheirParts()
    {
        // Arrange: the same specialty in two states, five postings each, at different pay.
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);
        AddPostings(5, SpecialtyA, Texas, CompUnitConstants.Hour, low: 200m);

        // Act
        await _sut.ComputeSnapshot(Day);

        // Assert
        var inOhio = CellFor(SpecialtyA, Ohio, CompUnitConstants.Hour)!;
        var inTexas = CellFor(SpecialtyA, Texas, CompUnitConstants.Hour)!;
        var national = CellFor(SpecialtyA, null, CompUnitConstants.Hour)!;
        Assert.Equal(inOhio.PostingCount + inTexas.PostingCount, national.PostingCount);
        Assert.Equal(150m, national.Median);
        Assert.Equal(100m, national.P25);
        Assert.Equal(200m, national.P75);

        var everything = CellFor(null, null, CompUnitConstants.Hour)!;
        Assert.Equal(10, everything.PostingCount);
    }

    [Fact]
    public async Task ComputeSnapshot_WritesTheDateAtMidnight_WhateverTimeOfDayItIsGiven()
    {
        // Arrange
        AddPostings(5, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);

        // Act
        await _sut.ComputeSnapshot(Day.AddHours(13).AddMinutes(7));

        // Assert
        Assert.All(context.PayRateSnapshot.AsNoTracking().ToList(), x => Assert.Equal(Day, x.SnapshotDate));
    }

    [Fact]
    public async Task PruneOld_RemovesSnapshotsPastRetention_AndKeepsTheRest()
    {
        // Arrange
        AddCell(Day.AddMonths(-19), null, null, null, CompUnitConstants.Hour, 5, 90m, 100m, 110m);
        AddCell(Day.AddMonths(-17), null, null, null, CompUnitConstants.Hour, 5, 90m, 100m, 110m);
        AddCell(Day, null, null, null, CompUnitConstants.Hour, 5, 90m, 100m, 110m);

        // Act
        var removed = await _sut.PruneOld(Day);

        // Assert
        Assert.Equal(1, removed);
        Assert.Equal(2, context.PayRateSnapshot.AsNoTracking().Count());
    }
}
