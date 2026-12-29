using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.Infrastructure;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>The workforce projection read (V3) and the pay context read (V4) over the embedded public aggregates.</summary>
public class MarketDataProjectionAndPayContextTests : MarketDataTestBase
{
    private readonly MarketDataService _market;
    private readonly RateBenchmarkService _pay;

    public MarketDataProjectionAndPayContextTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _market = GetService<MarketDataService>();
        _pay = GetService<RateBenchmarkService>(new RateBenchmarkSettings { MinimumPostings = 5 });
    }

    // ---------------------------------------------------------------------------------- projection

    [Fact]
    public async Task GetProjection_Nationally_IsASeriesOfYearsWithSupplyAndDemand()
    {
        var result = await _market.GetProjection(new ProjectionQueryModel { Profession = "anesthesiology" });

        Assert.True(result.HasData);
        Assert.Null(result.StateSlug);
        Assert.Equal(2023, result.Points.First().Year);
        Assert.Equal(2038, result.Points.Last().Year);
        Assert.All(result.Points, p =>
        {
            Assert.NotNull(p.Supply);
            Assert.NotNull(p.Demand);
            Assert.NotNull(p.Adequacy);
        });
        Assert.Equal(result.Points.Select(x => x.Year).Order(), result.Points.Select(x => x.Year));
        Assert.Contains(result.Sources, x => x.Key == MarketDataService.HrsaKey);
        Assert.Contains("FTE", result.Caveat);
    }

    [Fact]
    public async Task GetProjection_ForAState_IsThatStatesSeries_ByAbbreviationOrSlug()
    {
        var bySlug = await _market.GetProjection(new ProjectionQueryModel { Profession = "nurse-practitioners", State = "texas" });
        var byAbbr = await _market.GetProjection(new ProjectionQueryModel { Profession = "nurse-practitioners", State = "tx" });

        Assert.Equal("texas", bySlug.StateSlug);
        Assert.Equal(bySlug.Points.Count, byAbbr.Points.Count);
        Assert.NotEmpty(bySlug.Points);
    }

    [Fact]
    public async Task GetProjection_WhereHrsaPublishesNothing_HasNoDataAndNoZeroedPoints()
    {
        // Every profession/state pair either has a series or has none; none must never come back as zeros.
        foreach (var state in new[] { "wy", "vt", "ak", "dc" })
        {
            var result = await _market.GetProjection(new ProjectionQueryModel { Profession = "psychiatry", State = state });

            Assert.Equal(result.Points.Count > 0, result.HasData);
            Assert.All(result.Points, p => Assert.True(p.Supply is not null || p.Demand is not null));
        }
    }

    [Fact]
    public async Task GetProjection_AnUnknownProfessionOrState_IsRejected()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _market.GetProjection(new ProjectionQueryModel { Profession = "astrology" }));
        await Assert.ThrowsAsync<RequestValidationException>(() => _market.GetProjection(new ProjectionQueryModel { Profession = null }));
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _market.GetProjection(new ProjectionQueryModel { Profession = "anesthesiology", State = "atlantis" }));
    }

    // ---------------------------------------------------------------------------------- pay context

    private void AddCell(DbEntity.Specialty specialty, DbEntity.State? state, CompUnitConstants unit, int postings, decimal p25, decimal median, decimal p75)
    {
        context.PayRateSnapshot.Add(new DbEntity.PayRateSnapshot
        {
            SnapshotDate = new DateTime(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc),
            SpecialtyId = specialty.Id,
            StateId = state?.Id,
            CompUnit = unit,
            PostingCount = postings,
            P25 = p25,
            Median = median,
            P75 = p75,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task GetPayContext_PutsTheBlsBandAndTheAdvertisedBandOnOneHourlyAxis()
    {
        var anesthesiology = context.Specialty.AsNoTracking().First(x => x.Slug == "anesthesiology");
        var texas = StateByAbbr("TX");
        AddCell(anesthesiology, texas, CompUnitConstants.Week, 12, 4000m, 4800m, 5600m);

        var result = await _pay.GetPayContext(new PayContextQueryModel { SpecialtySlug = "anesthesiology", StateSlug = texas.Slug });

        Assert.True(result.HasOccupation);
        Assert.Equal("29-1211", result.SocCode);
        Assert.True(result.HasAdvertised);
        Assert.Equal(CompUnitConstants.Week, result.AdvertisedUnit);
        Assert.Equal(100m, result.AdvertisedHourlyP25);     // 4,000 / 40
        Assert.Equal(120m, result.AdvertisedHourlyMedian);  // 4,800 / 40
        Assert.Equal(140m, result.AdvertisedHourlyP75);
        Assert.Contains("40", result.ConversionRule);
        Assert.Contains("2,080", result.ConversionRule);
        Assert.Contains($"divided by {PayHours.HoursPerDay},", result.ConversionRule);
        Assert.Null(result.AdvertisedMarket);
        Assert.NotNull(result.StaffYear);
        Assert.NotNull(result.NationalStaffHourlyMedian);
    }

    [Fact]
    public async Task GetPayContext_PriceParityRestatesTheAdvertisedMedianAtNationalPrices()
    {
        var anesthesiology = context.Specialty.AsNoTracking().First(x => x.Slug == "anesthesiology");
        var texas = StateByAbbr("TX");
        AddCell(anesthesiology, texas, CompUnitConstants.Hour, 12, 90m, 100m, 110m);

        var result = await _pay.GetPayContext(new PayContextQueryModel { SpecialtySlug = "anesthesiology", StateSlug = texas.Slug });

        Assert.NotNull(result.StatePriceParity);
        Assert.Equal(Math.Round(100m / (result.StatePriceParity!.Value / 100m), 2, MidpointRounding.AwayFromZero), result.AdvertisedMedianAtNationalPrices);
        Assert.Contains(result.Sources, x => x.Key == MarketDataService.BeaKey);
        Assert.Contains(result.Sources, x => x.Key == MarketDataService.BlsKey);
    }

    [Fact]
    public async Task GetPayContext_WithoutAStateIsNational_AndHasNoParityOrFactor()
    {
        var result = await _pay.GetPayContext(new PayContextQueryModel { SpecialtySlug = "anesthesiology" });

        Assert.Null(result.StateSlug);
        Assert.Null(result.StatePriceParity);
        Assert.Null(result.DemoPayFactor);
        Assert.Equal(result.NationalStaffHourlyMedian, result.StaffHourlyMedian);
    }

    [Fact]
    public async Task GetPayContext_AStateMedianBlsDoesNotPublish_SaysSo_AndTheFactorFallsBack()
    {
        // Find a physician occupation / state pair that the loaded wage file leaves without a median.
        var suppressed = context.OccupationWage.AsNoTracking()
            .Where(x => x.StateId != null && x.SocCode == "29-1211" && x.HourlyMedian == null)
            .Select(x => x.StateId)
            .FirstOrDefault();
        Assert.NotNull(suppressed);
        var state = context.State.AsNoTracking().First(x => x.Id == suppressed);

        var result = await _pay.GetPayContext(new PayContextQueryModel { SpecialtySlug = "anesthesiology", StateSlug = state.Slug });

        Assert.Null(result.StaffHourlyMedian);
        Assert.False(string.IsNullOrWhiteSpace(result.StaffNote));
        Assert.True(result.DemoPayFactorIsFallback);
        Assert.InRange(result.DemoPayFactor!.Value, 0.85m, 1.20m);
        Assert.NotNull(result.NationalStaffHourlyMedian);
    }

    [Fact]
    public async Task GetPayContext_ACredentialWithNoOccupation_HasNoBlsFigures()
    {
        var result = await _pay.GetPayContext(new PayContextQueryModel { DisciplineSlug = "bcba", StateSlug = "texas" });

        Assert.False(result.HasOccupation);
        Assert.Null(result.SocCode);
        Assert.Null(result.StaffHourlyMedian);
        Assert.Null(result.NationalStaffHourlyMedian);
        Assert.Null(result.DemoPayFactor);
    }

    [Fact]
    public async Task GetPayContext_WithNoPostingsOnTheBoard_HasNoAdvertisedBand()
    {
        var result = await _pay.GetPayContext(new PayContextQueryModel { SpecialtySlug = "anesthesiology", StateSlug = "texas" });

        Assert.False(result.HasAdvertised);
        Assert.Null(result.AdvertisedHourlyMedian);
        Assert.Null(result.AdvertisedMedianAtNationalPrices);
    }

    [Fact]
    public async Task GetPayContext_AWiderMarketFallback_SaysWhichMarketTheAdvertisedBandIsOf()
    {
        var physician = context.Discipline.AsNoTracking().First(x => x.Code == "Physician");
        var texas = StateByAbbr("TX");
        context.PayRateSnapshot.Add(new DbEntity.PayRateSnapshot
        {
            SnapshotDate = new DateTime(2026, 10, 25, 0, 0, 0, DateTimeKind.Utc),
            DisciplineId = physician.Id,
            StateId = texas.Id,
            CompUnit = CompUnitConstants.Hour,
            PostingCount = 20,
            P25 = 150m,
            Median = 200m,
            P75 = 250m,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var result = await _pay.GetPayContext(new PayContextQueryModel { SpecialtySlug = "anesthesiology", StateSlug = texas.Slug });

        Assert.True(result.HasAdvertised);
        Assert.Equal(RateBenchmarkLevelConstants.DisciplineInState, result.AdvertisedLevel);
        Assert.Equal($"all {physician.Name} postings in Texas", result.AdvertisedMarket);
    }

    [Fact]
    public void ToHourly_AppliesTheStatedRule()
    {
        Assert.Equal(150m, RateBenchmarkService.ToHourly(150m, CompUnitConstants.Hour));
        Assert.Equal(111.11m, RateBenchmarkService.ToHourly(1000m, CompUnitConstants.Day));  // 1,000 / 9, the seeder's own day
        Assert.Equal(120m, RateBenchmarkService.ToHourly(4800m, CompUnitConstants.Week));
        Assert.Equal(79.33m, RateBenchmarkService.ToHourly(165000m, CompUnitConstants.Year));
        Assert.Null(RateBenchmarkService.ToHourly(null, CompUnitConstants.Year));
    }
}
