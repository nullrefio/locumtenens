using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>
/// V5, V6 and V10 over rows the tests write themselves, so each figure can be worked out by hand. The real files are
/// covered by the loader tests; here the arithmetic, the minimum-reports rule, the blank-is-not-zero rule and the
/// caller rules are what is pinned.
/// </summary>
public class MarketDataBuyersTests : MarketDataTestBase
{
    private readonly MarketDataService _sut;
    private readonly DbEntity.State _state;

    public MarketDataBuyersTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<MarketDataService>();
        _state = StateByAbbr("WY");
    }

    private void Hospital(string ccn, decimal? contract, decimal? salaries, string setting = "Urban", int? beds = 50, string? name = null, string? city = null)
    {
        context.HospitalContractLabor.Add(new DbEntity.HospitalContractLabor
        {
            Ccn = ccn, Name = name ?? $"Hospital {ccn}", City = city ?? "Casper", StateId = _state.Id, RuralUrban = setting,
            Beds = beds, ContractLaborDirectCare = contract, TotalSalaries = salaries,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private string LatestQuarter() => context.NursingHomeStaffingState.AsNoTracking().Max(x => x.Quarter)!;

    private void Home(string number, decimal total, decimal contract, decimal days = 5000, string? quarter = null)
    {
        context.NursingHomeStaffing.Add(new DbEntity.NursingHomeStaffing
        {
            ProviderNumber = number, Name = $"Home {number}", City = "Casper", StateId = _state.Id, Quarter = quarter ?? LatestQuarter(),
            RnHours = total / 4, LpnHours = total / 4, CnaHours = total / 2,
            RnContractHours = contract / 4, LpnContractHours = contract / 4, CnaContractHours = contract / 2,
            ResidentDays = days,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    // ---------------------------------------------------------------------------------- V5

    [Fact]
    public async Task StateBuyers_SumsContractLaborAndDividesBySalaries()
    {
        Hospital("510001", 100m, 1000m, "Rural");
        Hospital("510002", 300m, 1000m, "Rural");
        Hospital("510003", null, 2000m, "Rural");
        Hospital("510004", 0m, 1000m, "Rural");
        Hospital("510005", 600m, 3000m, "Rural");
        Hospital("510006", 200m, 1000m, "Urban");
        Hospital("510007", 0m, 1000m, "Urban");

        var result = await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "wy" });

        var h = result.Hospitals;
        Assert.Equal(7, h.HospitalCount);
        Assert.Equal(7, h.WithSalariesCount);
        Assert.Equal(4, h.ClaimedContractLaborCount);
        Assert.Equal(1200m, h.TotalContractLabor);
        Assert.Equal(10000m, h.TotalSalaries);
        Assert.Equal(0.12m, h.ContractLaborShare);
        Assert.Equal(7, h.Bands.Sum(x => x.Count));
        Assert.Equal(6, h.Bands.Count);
        Assert.Equal(3, h.Bands.Single(x => x.Label == "None claimed").Count);
        var rural = h.Settings.Single(x => x.Setting == "Rural");
        Assert.Equal(5, rural.Hospitals);
        Assert.Equal(1000m, rural.ContractLabor);
        Assert.Equal(0.125m, rural.Share);
        // Two urban reports are below the minimum, so no urban figure is published.
        Assert.Equal(2, h.Settings.Single(x => x.Setting == "Urban").Hospitals);
        Assert.Null(h.Settings.Single(x => x.Setting == "Urban").Share);
    }

    [Fact]
    public async Task StateBuyers_ABlankContractLine_IsNoneClaimed_NotAZeroInTheClaimedCount()
    {
        for (var i = 0; i < 5; i++) Hospital($"52000{i}", null, 1000m);

        var h = (await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" })).Hospitals;

        Assert.Equal(0, h.ClaimedContractLaborCount);
        Assert.Equal(5, h.Bands.Single(x => x.Label == "None claimed").Count);
    }

    [Fact]
    public async Task StateBuyers_WithFewerThanFiveReports_PublishesNoShareOrDistribution()
    {
        Hospital("530001", 100m, 1000m, "Rural");
        Hospital("530002", 100m, 1000m, "Urban");

        var h = (await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" })).Hospitals;

        Assert.Equal(2, h.WithSalariesCount);
        Assert.Null(h.ContractLaborShare);
        Assert.Empty(h.Bands);
        Assert.All(h.Settings, s => { Assert.Null(s.Share); Assert.Null(s.ContractLabor); });
    }

    [Fact]
    public async Task StateBuyers_LeavesOutAHospitalWithNoSalaryFigure()
    {
        Hospital("540001", 100m, null);

        var h = (await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" })).Hospitals;

        Assert.Equal(1, h.HospitalCount);
        Assert.Equal(0, h.WithSalariesCount);
        Assert.Null(h.TotalContractLabor);
    }

    [Fact]
    public async Task StateBuyers_NamesNoHospitalOrHome()
    {
        for (var i = 0; i < 5; i++) { Hospital($"55000{i}", 10m, 100m, name: $"Secret Hospital {i}"); Home($"55{i}000", 1000m, 100m); }

        var result = await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" });

        var json = System.Text.Json.JsonSerializer.Serialize(result);
        Assert.DoesNotContain("Secret Hospital", json);
        Assert.DoesNotContain("Home 55", json);
        Assert.DoesNotContain("Casper", json);
    }

    [Fact]
    public async Task StateBuyers_ForAnUnknownOrMissingState_Is422()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetStateBuyers(new StateBuyersQueryModel { State = "ZZ" }));
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetStateBuyers(new StateBuyersQueryModel { State = " " }));
    }

    // ---------------------------------------------------------------------------------- V6

    [Fact]
    public async Task StateBuyers_NursingHomes_CountsHomesByAgencyShareInTheLatestQuarterOnly()
    {
        Home("560001", 1000m, 0m);
        Home("560002", 1000m, 30m);
        Home("560003", 1000m, 80m);
        Home("560004", 1000m, 150m);
        Home("560005", 1000m, 500m);
        Home("560006", 1000m, 900m, quarter: "2000Q1");

        var n = (await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" })).NursingHomes;

        Assert.Equal(LatestQuarter(), n.LatestQuarter);
        Assert.Equal(5, n.HomeCount);
        Assert.Equal([1, 1, 1, 1, 0, 1], n.Bands.Select(x => x.Count));
        Assert.Equal(AgencyLabels(), n.Bands.Select(x => x.Label));
    }

    private static string[] AgencyLabels() => BuyerStatistics.AgencyBandLabels;

    [Fact]
    public async Task StateBuyers_NursingHomeTrend_HasFourQuartersWithStateAndNationalShares()
    {
        var n = (await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" })).NursingHomes;

        Assert.Equal(4, n.Trend.Count);
        Assert.Equal(n.Trend.Select(x => x.Quarter).OrderBy(x => x), n.Trend.Select(x => x.Quarter));
        Assert.All(n.Trend, p =>
        {
            Assert.InRange(p.NationalShare!.Value, 0m, 1m);
            Assert.InRange(p.StateShare!.Value, 0m, 1m);
        });
    }

    [Fact]
    public async Task StateBuyers_WithFewerThanFiveHomes_PublishesNoHistogram()
    {
        Home("570001", 1000m, 100m);

        var n = (await _sut.GetStateBuyers(new StateBuyersQueryModel { State = "WY" })).NursingHomes;

        Assert.Equal(1, n.HomeCount);
        Assert.Empty(n.Bands);
    }

    // ---------------------------------------------------------------------------------- V10

    private void SignInAsFacilityAt(string city, string stateAbbr, int? beds)
    {
        var facility = context.Facility.Single(x => x.Id == Facility.Id);
        facility.City = city;
        facility.StateId = StateByAbbr(stateAbbr).Id;
        facility.BedCount = beds;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        SignInAs(FacilityUser.Id);
    }

    [Fact]
    public async Task FacilityMarket_ForAClinician_IsForbidden()
    {
        SignInAs(Clinician.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetFacilityMarket());
    }

    [Fact]
    public async Task FacilityMarket_Anonymous_IsForbidden()
    {
        SignOut();
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetFacilityMarket());
    }

    [Fact]
    public async Task FacilityMarket_FindsTheCountyFromTheCityAndTheShortageForIt()
    {
        SignInAsFacilityAt("Casper", "WY", 150);

        var m = await _sut.GetFacilityMarket();

        Assert.Equal("city", m.CountyMethod);
        Assert.Equal("56025", m.CountyFips);
        Assert.Contains("Natrona", m.CountyName);
        Assert.Equal("WY", m.StateAbbr);
        Assert.NotEmpty(m.Sources);
    }

    [Fact]
    public async Task FacilityMarket_WithACityNotInTheZipTable_FallsBackToTheModalCountyOfItsJobs()
    {
        SignInAsFacilityAt("Nowhereville", "WY", 150);
        var job = AddJob(Facility.Id);
        job.CountyFips = "56013";
        AddJob(Facility.Id).CountyFips = "56013";
        AddJob(Facility.Id).CountyFips = "56025";
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var m = await _sut.GetFacilityMarket();

        Assert.Equal("jobs", m.CountyMethod);
        Assert.Equal("56013", m.CountyFips);
    }

    [Fact]
    public async Task FacilityMarket_WithNeitherCityNorJobs_HasNoCounty_AndSaysNothingAboutOne()
    {
        SignInAsFacilityAt("Nowhereville", "WY", 150);

        var m = await _sut.GetFacilityMarket();

        Assert.Null(m.CountyMethod);
        Assert.Null(m.CountyFips);
        Assert.Null(m.PrimaryCare);
    }

    [Fact]
    public async Task FacilityMarket_ComparesWithHospitalsInTheSameBedBand()
    {
        SignInAsFacilityAt("Casper", "WY", 150);
        // Five mid-size hospitals at 1% .. 5%, and a small one at 50% that must not move the band.
        for (var i = 1; i <= 5; i++) Hospital($"58000{i}", i * 10m, 1000m, beds: 150);
        Hospital("580009", 500m, 1000m, beds: 40);

        var h = (await _sut.GetFacilityMarket()).Hospitals!;

        Assert.Equal("100 to 299 beds", h.BedBand);
        Assert.False(h.WidenedToState);
        Assert.Equal(5, h.Hospitals);
        Assert.Equal(0.03m, h.Median);
        Assert.Equal(0.02m, h.P25);
        Assert.Equal(0.04m, h.P75);
    }

    [Fact]
    public async Task FacilityMarket_WithTooFewInTheBand_WidensToTheWholeState_AndSaysSo()
    {
        SignInAsFacilityAt("Casper", "WY", 450);
        for (var i = 1; i <= 5; i++) Hospital($"59000{i}", i * 10m, 1000m, beds: 60);

        var h = (await _sut.GetFacilityMarket()).Hospitals!;

        Assert.True(h.WidenedToState);
        Assert.Equal(5, h.Hospitals);
        Assert.NotNull(h.Median);
    }

    [Fact]
    public async Task FacilityMarket_WithNoBedCount_ComparesAgainstTheState()
    {
        SignInAsFacilityAt("Casper", "WY", null);
        for (var i = 1; i <= 5; i++) Hospital($"60000{i}", i * 10m, 1000m, beds: 60);

        var h = (await _sut.GetFacilityMarket()).Hospitals!;

        Assert.Null(h.BedBand);
        Assert.True(h.WidenedToState);
    }

    [Fact]
    public async Task FacilityMarket_WithTooFewHospitals_PublishesNoRange()
    {
        SignInAsFacilityAt("Casper", "WY", 150);
        Hospital("610001", 10m, 1000m, beds: 150);

        var h = (await _sut.GetFacilityMarket()).Hospitals!;

        Assert.Null(h.Median);
        Assert.Null(h.P25);
        Assert.Null(h.P75);
        Assert.Null(h.StateShare);
    }

    [Fact]
    public async Task FacilityMarket_CarriesTheStateNursingHomeAgencyShare()
    {
        SignInAsFacilityAt("Casper", "WY", 150);

        var m = await _sut.GetFacilityMarket();

        Assert.Equal(LatestQuarter(), m.NursingHomeQuarter);
        Assert.InRange(m.NursingHomeStateShare!.Value, 0m, 1m);
        Assert.InRange(m.NursingHomeNationalShare!.Value, 0m, 1m);
    }
}

public class BuyerStatisticsTests
{
    [Fact]
    public void HospitalShare_TreatsABlankContractLineAsNoneClaimed()
    {
        Assert.Equal(0m, BuyerStatistics.HospitalShare(null, 1000m));
        Assert.Equal(0m, BuyerStatistics.HospitalShare(0m, 1000m));
        Assert.Equal(0.1m, BuyerStatistics.HospitalShare(100m, 1000m));
    }

    [Fact]
    public void HospitalShare_WithoutSalaries_IsNull()
    {
        Assert.Null(BuyerStatistics.HospitalShare(100m, null));
        Assert.Null(BuyerStatistics.HospitalShare(100m, 0m));
    }

    [Fact]
    public void AgencyShare_WithNoHours_IsNull() => Assert.Null(BuyerStatistics.AgencyShare(0m, 0m));

    [Theory]
    [InlineData(0, 0)]
    [InlineData(0.0199, 1)]
    [InlineData(0.02, 2)]
    [InlineData(0.05, 3)]
    [InlineData(0.1, 4)]
    [InlineData(0.2, 5)]
    [InlineData(0.9, 5)]
    public void HospitalBand_PutsAnEdgeInTheBandAboveIt(double share, int band)
        => Assert.Equal(band, BuyerStatistics.HospitalBand((decimal)share));

    [Theory]
    [InlineData(null, null)]
    [InlineData(0, null)]
    [InlineData(99, 0)]
    [InlineData(100, 1)]
    [InlineData(299, 1)]
    [InlineData(300, 2)]
    public void BedBand_UsesUnder100_100To299_300Plus(int? beds, int? band) => Assert.Equal(band, BuyerStatistics.BedBand(beds));

    [Fact]
    public void Quantile_InterpolatesBetweenNeighbours()
    {
        decimal[] values = [0.01m, 0.02m, 0.03m, 0.04m];
        Assert.Equal(0.025m, BuyerStatistics.Quantile(values, 0.5m));
        Assert.Equal(0.01m, BuyerStatistics.Quantile(values, 0m));
        Assert.Equal(0.04m, BuyerStatistics.Quantile(values, 1m));
    }

    [Fact]
    public void MatchKey_IgnoresCaseAndPunctuation_ButNotWords()
    {
        Assert.Equal(BuyerStatistics.MatchKey("St. Mary's Hospital & Clinics", "Fort Worth", "tx"),
            BuyerStatistics.MatchKey("ST MARYS HOSPITAL AND CLINICS", "FORT  WORTH", "TX"));
        Assert.NotEqual(BuyerStatistics.MatchKey("St Marys Hospital", "Dallas", "TX"), BuyerStatistics.MatchKey("St Marys Medical Center", "Dallas", "TX"));
        Assert.NotEqual(BuyerStatistics.MatchKey("St Marys", "Dallas", "TX"), BuyerStatistics.MatchKey("St Marys", "Dallas", "OK"));
    }
}
