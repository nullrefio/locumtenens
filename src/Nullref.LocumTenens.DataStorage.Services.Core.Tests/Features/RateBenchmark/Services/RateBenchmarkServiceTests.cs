using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.RateBenchmark.Services;

/// <summary>
/// The reads: the fallback path, "not enough data" instead of a zero, the unit rule, the band edges
/// of the facility check, the calculator's treatment of stipends, and the federal per diem.
/// </summary>
public class RateBenchmarkServiceTests : RateBenchmarkTestBase
{
    private static readonly DateTime Day = new(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc);

    private readonly RateBenchmarkService _sut;

    public RateBenchmarkServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<RateBenchmarkService>(Settings);
    }

    private RateBenchmarkQueryModel Query(
        DbEntity.Specialty? specialty = null, DbEntity.State? state = null,
        CompUnitConstants? unit = CompUnitConstants.Hour, DbEntity.Discipline? discipline = null)
        => new()
        {
            SpecialtySlug = specialty?.Slug,
            StateSlug = state?.Slug,
            DisciplineSlug = discipline?.Slug,
            CompUnit = unit,
        };

    // ---------------------------------------------------------------------------------- Get

    [Fact]
    public async Task Get_ACellThatExists_IsReturnedAsRequested()
    {
        // Arrange
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 12, 90m, 100m, 120m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        // Assert
        Assert.True(result.HasData);
        Assert.Equal(RateBenchmarkLevelConstants.Requested, result.Level);
        Assert.Equal(12, result.PostingCount);
        Assert.Equal(90m, result.P25);
        Assert.Equal(100m, result.Median);
        Assert.Equal(120m, result.P75);
        Assert.Equal(SpecialtyA.Slug, result.SpecialtySlug);
        Assert.Equal(Ohio.Name, result.StateName);
        Assert.Equal(new LocalDate(2026, 10, 25), result.AsOfDate);
        Assert.Equal(Settings.MinimumPostings, result.MinimumPostings);
    }

    [Fact]
    public async Task Get_WhenTheSpecialtyInTheStateIsTooThin_FallsBackToTheCredentialInTheState()
    {
        // Arrange: no specialty-in-state cell, but the credential has one in the state.
        var discipline = DisciplineOf(SpecialtyA);
        AddCell(Day, discipline, null, Ohio, CompUnitConstants.Hour, 30, 80m, 95m, 115m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        // Assert
        Assert.True(result.HasData);
        Assert.Equal(RateBenchmarkLevelConstants.DisciplineInState, result.Level);
        Assert.Equal(discipline.Slug, result.DisciplineSlug);
        Assert.Null(result.SpecialtySlug);
        Assert.Equal(Ohio.Slug, result.StateSlug);
        Assert.Equal(95m, result.Median);
    }

    [Fact]
    public async Task Get_WhenTheStateIsTooThin_FallsBackToTheSpecialtyNationally()
    {
        // Arrange: nothing in the state at all, but the specialty has a national cell.
        AddCell(Day, null, SpecialtyA, null, CompUnitConstants.Hour, 80, 85m, 105m, 130m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        // Assert
        Assert.True(result.HasData);
        Assert.Equal(RateBenchmarkLevelConstants.SpecialtyNationally, result.Level);
        Assert.Equal(SpecialtyA.Slug, result.SpecialtySlug);
        Assert.Null(result.StateSlug);
        Assert.Equal(105m, result.Median);
    }

    [Fact]
    public async Task Get_TheNarrowestCellWins_WhenSeveralExist()
    {
        // Arrange
        var discipline = DisciplineOf(SpecialtyA);
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 8, 1m, 2m, 3m);
        AddCell(Day, discipline, null, Ohio, CompUnitConstants.Hour, 40, 10m, 20m, 30m);
        AddCell(Day, null, SpecialtyA, null, CompUnitConstants.Hour, 90, 100m, 200m, 300m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        // Assert
        Assert.Equal(RateBenchmarkLevelConstants.Requested, result.Level);
        Assert.Equal(2m, result.Median);
    }

    [Fact]
    public async Task Get_WithNoCellAnywhereOnThePath_SaysNotEnoughData_NeverZero()
    {
        // Arrange: a snapshot exists, but not for this market.
        AddCell(Day, null, SpecialtyB, null, CompUnitConstants.Hour, 20, 50m, 60m, 70m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        // Assert
        Assert.False(result.HasData);
        Assert.Null(result.Level);
        Assert.Null(result.PostingCount);
        Assert.Null(result.P25);
        Assert.Null(result.Median);
        Assert.Null(result.P75);
        Assert.Equal(new LocalDate(2026, 10, 25), result.AsOfDate);
    }

    [Fact]
    public async Task Get_BeforeAnySnapshotExists_SaysNotEnoughData()
    {
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        Assert.False(result.HasData);
        Assert.Null(result.AsOfDate);
        Assert.Null(result.Median);
    }

    [Fact]
    public async Task Get_ReadsTheLatestSnapshot_NotAnOlderOne()
    {
        // Arrange
        AddCell(Day.AddDays(-7), null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 1m, 2m, 3m);
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 10m, 20m, 30m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio));

        // Assert
        Assert.Equal(20m, result.Median);
    }

    [Fact]
    public async Task Get_APayUnitIsNeverBorrowedFromAnotherUnit()
    {
        // Arrange: only weekly pay exists.
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Week, 10, 3000m, 3500m, 4000m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio, unit: CompUnitConstants.Hour));

        // Assert
        Assert.False(result.HasData);
        Assert.Equal(CompUnitConstants.Hour, result.CompUnit);
    }

    [Fact]
    public async Task Get_WithNoUnit_UsesTheUnitWithTheMostPostings()
    {
        // Arrange
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 7, 90m, 100m, 110m);
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Week, 25, 3000m, 3500m, 4000m);

        // Act
        var result = await _sut.Get(Query(SpecialtyA, Ohio, unit: null));

        // Assert
        Assert.Equal(CompUnitConstants.Week, result.CompUnit);
        Assert.Equal(3500m, result.Median);
    }

    [Fact]
    public async Task Get_AnUnknownSlug_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.Get(new RateBenchmarkQueryModel { SpecialtySlug = "no-such-specialty" }));
    }

    [Fact]
    public async Task Get_WithNothingAsked_ReadsTheWholeBoard()
    {
        // Arrange
        AddCell(Day, null, null, null, CompUnitConstants.Hour, 500, 70m, 95m, 140m);

        // Act
        var result = await _sut.Get(new RateBenchmarkQueryModel { CompUnit = CompUnitConstants.Hour });

        // Assert
        Assert.True(result.HasData);
        Assert.Equal(500, result.PostingCount);
        Assert.Null(result.SpecialtySlug);
        Assert.Null(result.StateSlug);
    }

    // ---------------------------------------------------------------------------------- GetTrend

    [Fact]
    public async Task GetTrend_ReturnsOnePointPerWeek_TheLastSnapshotInIt()
    {
        // Arrange: three snapshots in one week (Mon 12 Oct - Sun 18 Oct) and one the next week.
        var monday = new DateTime(2026, 10, 12, 0, 0, 0, DateTimeKind.Utc);
        AddCell(monday, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 1m, 2m, 3m);
        AddCell(monday.AddDays(3), null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 10m, 20m, 30m);
        AddCell(monday.AddDays(13), null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 100m, 200m, 300m);

        // Act
        var result = await _sut.GetTrend(new RateTrendQueryModel
        {
            SpecialtySlug = SpecialtyA.Slug, StateSlug = Ohio.Slug, CompUnit = CompUnitConstants.Hour,
        });

        // Assert
        Assert.True(result.HasData);
        Assert.Equal(2, result.Points.Count);
        Assert.Equal(new LocalDate(2026, 10, 12), result.Points[0].WeekStart);
        Assert.Equal(20m, result.Points[0].Median);
        Assert.Equal(new LocalDate(2026, 10, 19), result.Points[1].WeekStart);
        Assert.Equal(200m, result.Points[1].Median);
    }

    [Fact]
    public async Task GetTrend_OnlyReturnsTheWeeksAsked()
    {
        // Arrange
        AddCell(Day.AddDays(-70), null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 1m, 2m, 3m);
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 10, 10m, 20m, 30m);

        // Act
        var result = await _sut.GetTrend(new RateTrendQueryModel
        {
            SpecialtySlug = SpecialtyA.Slug, StateSlug = Ohio.Slug, CompUnit = CompUnitConstants.Hour, Weeks = 4,
        });

        // Assert
        Assert.Single(result.Points);
        Assert.Equal(20m, result.Points[0].Median);
    }

    [Fact]
    public async Task GetTrend_UsesTheSameFallbackCellAsTheBenchmark()
    {
        // Arrange: only a national cell exists.
        AddCell(Day, null, SpecialtyA, null, CompUnitConstants.Hour, 50, 85m, 105m, 130m);

        // Act
        var result = await _sut.GetTrend(new RateTrendQueryModel
        {
            SpecialtySlug = SpecialtyA.Slug, StateSlug = Ohio.Slug, CompUnit = CompUnitConstants.Hour,
        });

        // Assert
        Assert.True(result.HasData);
        Assert.Equal(RateBenchmarkLevelConstants.SpecialtyNationally, result.Level);
        Assert.Equal(105m, result.Points.Single().Median);
    }

    [Fact]
    public async Task GetTrend_WithNoData_HasNoPoints()
    {
        var result = await _sut.GetTrend(new RateTrendQueryModel { SpecialtySlug = SpecialtyA.Slug, CompUnit = CompUnitConstants.Hour });

        Assert.False(result.HasData);
        Assert.Empty(result.Points);
    }

    // ---------------------------------------------------------------------------------- CheckRate

    private RateCheckQueryModel Check(decimal rate, decimal? max = null) => new()
    {
        SpecialtySlug = SpecialtyA.Slug,
        StateSlug = Ohio.Slug,
        CompUnit = CompUnitConstants.Hour,
        ProposedRate = rate,
        ProposedRateMax = max,
    };

    [Theory]
    [InlineData(99.99, RateBandConstants.Low)]
    [InlineData(100, RateBandConstants.Typical)]
    [InlineData(140, RateBandConstants.Typical)]
    [InlineData(200, RateBandConstants.Typical)]
    [InlineData(200.01, RateBandConstants.High)]
    public async Task CheckRate_BandsAreDeterministic_AtExactlyP25AndP75(double rate, RateBandConstants expected)
    {
        // Arrange
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 20, 100m, 150m, 200m);
        SignInAs(FacilityUser.Id);

        // Act
        var result = await _sut.CheckRate(Check((decimal)rate));

        // Assert
        Assert.Equal(expected, result.Band);
        Assert.Equal((decimal)rate, result.ComparedRate);
    }

    [Fact]
    public async Task CheckRate_ABand_IsComparedAtItsMidpoint()
    {
        // Arrange
        AddCell(Day, null, SpecialtyA, Ohio, CompUnitConstants.Hour, 20, 100m, 150m, 200m);
        SignInAs(FacilityUser.Id);

        // Act: 60-120 is low at its bottom but its midpoint, 90, is what is compared.
        var result = await _sut.CheckRate(Check(60m, 120m));

        // Assert
        Assert.Equal(90m, result.ComparedRate);
        Assert.Equal(RateBandConstants.Low, result.Band);
    }

    [Fact]
    public async Task CheckRate_WithNoData_HasNoBand_AndSaysWhy()
    {
        // Arrange
        SignInAs(FacilityUser.Id);

        // Act
        var result = await _sut.CheckRate(Check(150m));

        // Assert
        Assert.Null(result.Band);
        Assert.False(result.Benchmark.HasData);
    }

    [Fact]
    public async Task CheckRate_ReportsTheLevelItCompared_WhenItFellBack()
    {
        // Arrange
        AddCell(Day, null, SpecialtyA, null, CompUnitConstants.Hour, 60, 100m, 150m, 200m);
        SignInAs(FacilityUser.Id);

        // Act
        var result = await _sut.CheckRate(Check(150m));

        // Assert
        Assert.Equal(RateBenchmarkLevelConstants.SpecialtyNationally, result.Benchmark.Level);
        Assert.Equal(RateBandConstants.Typical, result.Band);
    }

    [Fact]
    public async Task CheckRate_ForAClinician_IsForbidden()
    {
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.CheckRate(Check(150m)));
    }

    [Fact]
    public async Task CheckRate_WhenSignedOut_IsForbidden()
    {
        SignOut();

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.CheckRate(Check(150m)));
    }

    // ---------------------------------------------------------------------------------- GetUnderpriced

    [Fact]
    public async Task GetUnderpriced_ListsOnlyTheCallersOwnPostingsBelowTheTypicalRange()
    {
        // Arrange: the market's typical range is 100-200 an hour. A posting is compared with its own
        // credential and specialty in its state, which is the cell the benchmark asks for first.
        AddCell(Day, DisciplineOf(SpecialtyA), SpecialtyA, Ohio, CompUnitConstants.Hour, 30, 100m, 150m, 200m);
        var low = AddPostings(1, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 60m).Single();
        AddPostings(1, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 100m);   // on the edge: typical
        AddPostings(1, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 250m);   // high

        var otherFacility = AddFacility();
        AddPostings(1, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 50m, facilityId: otherFacility.Id);

        AddApplication(Clinician.Id, low.Id);
        SignInAs(FacilityUser.Id);

        // Act
        var result = await _sut.GetUnderpriced();

        // Assert
        var item = Assert.Single(result.Items);
        Assert.Equal(low.ReferenceId, item.ReferenceId);
        Assert.Equal(60m, item.PostedRate);
        Assert.Equal(100m, item.TypicalLow);
        Assert.Equal(1, item.ApplicationCount);
    }

    [Fact]
    public async Task GetUnderpriced_APostingWithNoMarketData_IsNeverListed()
    {
        // Arrange
        AddPostings(1, SpecialtyA, Ohio, CompUnitConstants.Hour, low: 1m);
        SignInAs(FacilityUser.Id);

        // Act
        var result = await _sut.GetUnderpriced();

        // Assert
        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task GetUnderpriced_ForAClinician_IsForbidden()
    {
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetUnderpriced());
    }

    // ---------------------------------------------------------------------------------- Calculate

    [Fact]
    public async Task Calculate_KeepsStipendsOutOfTheTaxableFigure_AndGivesTheBlendedRate()
    {
        // Act
        var result = await _sut.Calculate(new PayCalculatorInputModel
        {
            HourlyRate = 30m, HoursPerWeek = 40m, Weeks = 13, HousingStipendWeekly = 800m, MealsStipendWeekly = 200m,
        });

        // Assert
        Assert.Equal(1200m, result.WeeklyTaxable);
        Assert.Equal(1000m, result.WeeklyStipends);
        Assert.Equal(2200m, result.WeeklyGross);
        Assert.Equal(28_600m, result.ContractTotal);
        Assert.Equal(55m, result.BlendedHourly);
        Assert.Null(result.GsaReference);
    }

    [Fact]
    public async Task Calculate_AWeeklyTaxableFigure_IsUsedAsEntered()
    {
        var result = await _sut.Calculate(new PayCalculatorInputModel { WeeklyTaxablePay = 1500m, HoursPerWeek = 36m, Weeks = 8 });

        Assert.Equal(1500m, result.WeeklyTaxable);
        Assert.Equal(12_000m, result.ContractTotal);
    }

    [Fact]
    public async Task Calculate_TheGsaReference_IsShownBesideTheResult_AndNeverAddedToIt()
    {
        // Arrange
        SeedGsa();

        // Act
        var result = await _sut.Calculate(new PayCalculatorInputModel
        {
            HourlyRate = 30m, HoursPerWeek = 40m, Weeks = 13, UseGsaReference = true, StateSlug = Ohio.Slug,
        });

        // Assert: the reference exists, and the pay figures are exactly what they would be without it.
        Assert.NotNull(result.GsaReference);
        Assert.Equal(113 * 7, result.GsaReference!.LodgingWeekly);
        Assert.Equal(0m, result.WeeklyStipends);
        Assert.Equal(1200m, result.WeeklyGross);
        Assert.Equal(30m, result.BlendedHourly);
    }

    [Fact]
    public async Task Calculate_NeitherRateGiven_IsRejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Calculate(new PayCalculatorInputModel { HoursPerWeek = 40m, Weeks = 13 }));
    }

    [Fact]
    public async Task Calculate_BothRatesGiven_IsRejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Calculate(new PayCalculatorInputModel { HourlyRate = 30m, WeeklyTaxablePay = 1200m, HoursPerWeek = 40m, Weeks = 13 }));
    }

    [Fact]
    public async Task Calculate_AGsaReferenceWithNoState_IsRejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Calculate(new PayCalculatorInputModel { HourlyRate = 30m, HoursPerWeek = 40m, Weeks = 13, UseGsaReference = true }));
    }

    // ---------------------------------------------------------------------------------- GetPerDiem

    private void SeedGsa(int fiscalYear = 2027)
    {
        var begin = new DateTime(fiscalYear - 1, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(fiscalYear, 9, 30, 0, 0, 0, DateTimeKind.Utc);
        var asOf = new DateTime(fiscalYear - 1, 9, 1, 0, 0, 0, DateTimeKind.Utc);
        const string Source = "https://www.gsa.gov/travel/plan-a-trip/per-diem-rates";

        context.GsaPerDiemRate.AddRange(
            new DbEntity.GsaPerDiemRate
            {
                FiscalYear = fiscalYear, StateId = null, Destination = "Standard CONUS", SeasonBegin = begin, SeasonEnd = end,
                LodgingNightly = 113, MealsDaily = 68, SourceUrl = Source, AsOfDate = asOf,
            },
            new DbEntity.GsaPerDiemRate
            {
                FiscalYear = fiscalYear, StateId = Ohio.Id, Destination = "Columbus", County = "Franklin", SeasonBegin = begin, SeasonEnd = end,
                LodgingNightly = 150, MealsDaily = 74, SourceUrl = Source, AsOfDate = asOf,
            },
            new DbEntity.GsaPerDiemRate
            {
                FiscalYear = fiscalYear, StateId = Ohio.Id, Destination = "Sandusky", County = "Erie", SeasonBegin = begin, SeasonEnd = new DateTime(fiscalYear, 4, 30, 0, 0, 0, DateTimeKind.Utc),
                LodgingNightly = 120, MealsDaily = 68, SourceUrl = Source, AsOfDate = asOf,
            },
            new DbEntity.GsaPerDiemRate
            {
                FiscalYear = fiscalYear, StateId = Ohio.Id, Destination = "Sandusky", County = "Erie", SeasonBegin = new DateTime(fiscalYear, 5, 1, 0, 0, 0, DateTimeKind.Utc), SeasonEnd = end,
                LodgingNightly = 210, MealsDaily = 74, SourceUrl = Source, AsOfDate = asOf,
            });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task GetPerDiem_ANamedPlace_BeatsTheStandardRate()
    {
        // Arrange
        SeedGsa();

        // Act
        var result = await _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, City = "columbus", OnDate = new LocalDate(2027, 1, 15) });

        // Assert
        Assert.Equal("Columbus", result.Place);
        Assert.False(result.IsStandardRate);
        Assert.Equal(150, result.LodgingNightly);
        Assert.Equal(1050, result.LodgingWeekly);
        Assert.Equal(74 * 7, result.MealsWeekly);
    }

    [Fact]
    public async Task GetPerDiem_ACountyName_AlsoMatches()
    {
        SeedGsa();

        var result = await _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, City = "Franklin", OnDate = new LocalDate(2027, 1, 15) });

        Assert.Equal("Columbus", result.Place);
    }

    [Fact]
    public async Task GetPerDiem_APlaceGsaDoesNotName_GetsTheStandardRate()
    {
        SeedGsa();

        var result = await _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, City = "Smallville", OnDate = new LocalDate(2027, 1, 15) });

        Assert.True(result.IsStandardRate);
        Assert.Equal(113, result.LodgingNightly);
        Assert.Equal(68, result.MealsDaily);
        Assert.Equal(2027, result.FiscalYear);
    }

    [Theory]
    [InlineData(2027, 1, 15, 120)]
    [InlineData(2027, 7, 15, 210)]
    public async Task GetPerDiem_ASeasonalPlace_UsesTheRateInSeasonOnTheDate(int year, int month, int day, int expectedLodging)
    {
        SeedGsa();

        var result = await _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, City = "Sandusky", OnDate = new LocalDate(year, month, day) });

        Assert.Equal(expectedLodging, result.LodgingNightly);
    }

    [Fact]
    public async Task GetPerDiem_OctoberStartsTheNextFiscalYear()
    {
        // Arrange: only FY2027 (Oct 2026 - Sep 2027) is loaded.
        SeedGsa();

        // Act: 1 October 2026 is in FY2027.
        var result = await _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, OnDate = new LocalDate(2026, 10, 1) });

        // Assert
        Assert.Equal(2027, result.FiscalYear);
    }

    [Fact]
    public async Task GetPerDiem_PastTheLoadedYear_UsesTheLatestLoadedYear_AndSaysWhichYear()
    {
        // Arrange
        SeedGsa();

        // Act
        var result = await _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, City = "Sandusky", OnDate = new LocalDate(2028, 7, 15) });

        // Assert: July in the loaded year, labelled as that year.
        Assert.Equal(2027, result.FiscalYear);
        Assert.Equal(210, result.LodgingNightly);
    }

    [Theory]
    [InlineData("AK")]
    [InlineData("HI")]
    public async Task GetPerDiem_AStateOutsideConus_HasNoReference_NotTheStandardRate(string abbr)
    {
        // Arrange
        SeedGsa();
        var state = context.State.AsNoTracking().FirstOrDefault(x => x.Abbr == abbr);
        Assert.NotNull(state);

        // Act / Assert
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = state.Slug, OnDate = new LocalDate(2027, 1, 15) }));
    }

    [Fact]
    public async Task GetPerDiem_WithNothingLoaded_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(
            () => _sut.GetPerDiem(new PerDiemQueryModel { StateSlug = Ohio.Slug, OnDate = new LocalDate(2027, 1, 15) }));
    }
}
