using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>
/// The reads over the real, embedded public aggregates. Figures asserted here were checked against the
/// source files on 2026-11-17 (see <c>tools/market-data/build.py</c>); a refresh of the data may move them, which
/// is the point of pinning a few.
/// </summary>
public class MarketDataServiceTests : MarketDataTestBase
{
    private readonly MarketDataService _sut;

    public MarketDataServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<MarketDataService>();
    }

    private static StateMetricPointModel State(StateMetricModel model, string abbr)
        => model.States.Single(x => x.StateAbbr == abbr);

    // ---------------------------------------------------------------------------------- sources

    [Fact]
    public async Task GetSources_ListsEverySourceWithPublisherAsOfAndLicence()
    {
        var result = await _sut.GetSources();

        Assert.Equal(10, result.Items.Count);
        Assert.All(result.Items, s =>
        {
            Assert.False(string.IsNullOrWhiteSpace(s.Publisher));
            Assert.False(string.IsNullOrWhiteSpace(s.Licence));
            Assert.False(string.IsNullOrWhiteSpace(s.AsOf));
            Assert.StartsWith("https://", s.Url);
            Assert.True(s.RowCount > 0);
        });
    }

    [Fact]
    public async Task GetSources_TheZipTableCreditsGeoNamesUnderCcBy_AndNamesTheHudCrosswalk()
    {
        var result = await _sut.GetSources();

        var zip = result.Items.Single(x => x.Key == "geonames-zip");
        Assert.Contains("CC BY 4.0", zip.Licence);
        Assert.Contains("geonames.org", zip.Licence);
        Assert.Contains("HUD", zip.Publisher + zip.Licence);
    }

    [Fact]
    public async Task GetSources_TheContractLaborSourceSaysWhichFiscalYearsTheFileCovers()
    {
        var result = await _sut.GetSources();

        // The CMS "2024" file holds fiscal years that BEGIN between October 2023 and September 2024; calling it
        // "ending 2024" put most of its reports in the wrong year.
        var cost = result.Items.Single(x => x.Key == "cms-cost-report");
        Assert.Contains("beginning Oct 2023", cost.AsOf);
        Assert.DoesNotContain("ending", cost.AsOf);
    }

    [Fact]
    public async Task GetSources_TheIndeedSeriesCreditsIndeedHiringLabUnderCcBy()
    {
        var result = await _sut.GetSources();

        var indeed = result.Items.Single(x => x.Key == "indeed-postings");
        Assert.Equal("Indeed Hiring Lab", indeed.Publisher);
        Assert.Contains("CC BY 4.0", indeed.Licence);
        Assert.Contains("Indeed Hiring Lab", indeed.Licence);
    }

    [Fact]
    public async Task GetProfessions_IsTheMapTheMarketPagesOffer()
    {
        var result = await _sut.GetProfessions();

        Assert.Equal(MarketProfessionMap.All.Count, result.Items.Count);
        Assert.All(result.Items, p => Assert.False(string.IsNullOrWhiteSpace(p.Label)));
    }

    // ---------------------------------------------------------------------------------- projected adequacy

    [Fact]
    public async Task GetStateMetric_ProjectedAdequacy_Anesthesiology2038_IsTheHeadlineShortage()
    {
        var result = await _sut.GetStateMetric(new StateMetricQueryModel
        {
            Metric = MarketMetricConstants.ProjectedAdequacy,
            Profession = "anesthesiology",
        });

        Assert.Equal("2038", result.Period);
        Assert.Equal("Fraction", result.Unit);
        Assert.Equal(0.83m, Math.Round(result.NationalValue!.Value, 2));
        Assert.Equal(0.28m, Math.Round(State(result, "ID").Value!.Value, 2));
        Assert.Equal(0.48m, Math.Round(State(result, "MS").Value!.Value, 2));
        Assert.Equal(51, result.States.Count);
        Assert.Contains(result.Sources, s => s.Key == "hrsa-projections");
    }

    [Fact]
    public async Task GetStateMetric_ProjectedAdequacy_ReadsTheYearAsked()
    {
        var latest = await _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.ProjectedAdequacy, Profession = "psychiatry" });
        var earlier = await _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.ProjectedAdequacy, Profession = "psychiatry", Year = 2025 });

        Assert.Equal("2038", latest.Period);
        Assert.Equal("2025", earlier.Period);
        Assert.NotEqual(latest.NationalValue, earlier.NationalValue);
    }

    [Fact]
    public async Task GetStateMetric_ProjectedAdequacy_AStateWithNoPublishedValueIsNullWithANote_NeverZero()
    {
        // HRSA publishes no supply for some professions in some places; none of the mapped ones today, so blank one out.
        var idaho = StateByAbbr("ID");
        var row = context.WorkforceProjection.First(x => x.StateId == idaho.Id && x.Profession == "Anesthesiology Physicians" && x.Year == 2038);
        row.Supply = null;
        row.Adequacy = null;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var result = await _sut.GetStateMetric(new StateMetricQueryModel
        {
            Metric = MarketMetricConstants.ProjectedAdequacy,
            Profession = "anesthesiology",
        });

        var point = State(result, "ID");
        Assert.Null(point.Value);
        Assert.Equal("not published", point.Note);
        Assert.DoesNotContain(result.States, s => s.Value == 0m);
    }

    [Fact]
    public async Task GetStateMetric_ProjectedAdequacy_NeedsAKnownProfession()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.ProjectedAdequacy }));
        await Assert.ThrowsAsync<RequestValidationException>(() =>
            _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.ProjectedAdequacy, Profession = "astrology" }));
    }

    [Fact]
    public async Task GetStateMetric_WithNoMetric_IsAValidationError()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetStateMetric(new StateMetricQueryModel()));
    }

    // ---------------------------------------------------------------------------------- nursing homes

    [Fact]
    public async Task GetStateMetric_NursingHomeAgencyShare_IsTheLatestQuartersContractShare()
    {
        var result = await _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.NursingHomeAgencyShare });

        Assert.Equal("2026Q2", result.Period);
        Assert.Equal(0.058m, Math.Round(result.NationalValue!.Value, 3));
        Assert.Equal(0.236m, Math.Round(State(result, "VT").Value!.Value, 3));
        Assert.Equal(0.010m, Math.Round(State(result, "AL").Value!.Value, 3));
        Assert.Equal(result.States.Max(x => x.Value), State(result, "VT").Value);
        Assert.Contains(result.Sources, s => s.Key == "cms-pbj");
    }

    // ---------------------------------------------------------------------------------- hospitals

    [Fact]
    public async Task GetStateMetric_HospitalContractLabor_IsContractLaborOverSalaries_AndNationalIsAboutFivePercent()
    {
        var result = await _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.HospitalContractLaborShare });

        Assert.InRange(result.NationalValue!.Value, 0.04m, 0.06m);
        Assert.NotNull(State(result, "TX").Value);
        Assert.InRange(State(result, "UT").Value!.Value, 0.005m, 0.03m);
    }

    [Fact]
    public async Task GetStateMetric_HospitalContractLabor_AThinStateIsNotShown()
    {
        // Thin the state to under the minimum without touching the shipped file.
        var texas = StateByAbbr("TX");
        var row = context.HospitalContractLaborState.First(x => x.StateId == texas.Id);
        row.ReportsWithSalaries = 3;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var result = await _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.HospitalContractLaborShare });

        var point = State(result, "TX");
        Assert.Null(point.Value);
        Assert.Contains("fewer than 5", point.Note);
    }

    // ---------------------------------------------------------------------------------- price parity

    [Fact]
    public async Task GetStateMetric_PriceParity_IsTheLatestYearWithTheCountryAt100()
    {
        var result = await _sut.GetStateMetric(new StateMetricQueryModel { Metric = MarketMetricConstants.PriceParity });

        Assert.Equal("Index", result.Unit);
        Assert.Equal("2024", result.Period);
        Assert.Equal(100m, result.NationalValue);
        Assert.True(State(result, "CA").Value > 100m);
        Assert.True(State(result, "MS").Value < 100m);
    }

    // ---------------------------------------------------------------------------------- postings index

    [Fact]
    public async Task GetPostingsIndex_ReturnsTheHealthcareSectorsWeekly()
    {
        var result = await _sut.GetPostingsIndex(new PostingsIndexQueryModel());

        Assert.Equal(7, result.Series.Count);
        Assert.Equal(new LocalDate(2026, 11, 6), result.LatestDate);
        Assert.Equal("1 February 2020 = 100", result.Baseline);
        var nursing = result.Series.Single(x => x.Sector == "Nursing");
        Assert.Equal(111.1m, nursing.Points[^1].Value);
        Assert.All(nursing.Points.Zip(nursing.Points.Skip(1)), p => Assert.Equal(7, (p.Second.Date - p.First.Date).Days));
        Assert.Contains(result.Sources, s => s.Publisher == "Indeed Hiring Lab");
    }

    [Fact]
    public async Task GetPostingsIndex_CanBeNarrowedToOneSector()
    {
        var result = await _sut.GetPostingsIndex(new PostingsIndexQueryModel { Sector = "Physicians & Surgeons" });

        var only = Assert.Single(result.Series);
        Assert.Equal(196.0m, only.Points[^1].Value);
    }

    [Fact]
    public async Task GetPostingsIndex_AnUnknownSectorIsAnEmptyAnswer_NotAnError()
    {
        var result = await _sut.GetPostingsIndex(new PostingsIndexQueryModel { Sector = "Astrology" });

        Assert.Empty(result.Series);
        Assert.Null(result.LatestDate);
    }

    // ---------------------------------------------------------------------------------- shortage meets pay

    [Fact]
    public async Task GetShortagePay_CountsOnlyTheProfessionsOpenDemoPostings_ByState()
    {
        AddPostings(3, "Physician", "anesthesiology", "TX");
        AddPostings(2, "Physician", "family-practice", "TX");      // another specialty: not counted
        AddPostings(4, "NP", "anesthesiology", "TX");              // another credential: not counted
        AddPostings(1, "Physician", "anesthesiology", "OH");

        var result = await _sut.GetShortagePay(new ShortagePayQueryModel { Profession = "anesthesiology" });

        Assert.Equal(3, result.States.Single(x => x.StateAbbr == "TX").DemoPostings);
        Assert.Equal(1, result.States.Single(x => x.StateAbbr == "OH").DemoPostings);
        Assert.Equal(0, result.States.Single(x => x.StateAbbr == "VT").DemoPostings);
    }

    [Fact]
    public async Task GetShortagePay_IgnoresClosedPostings()
    {
        AddPostings(2, "Physician", "anesthesiology", "TX");
        foreach (var job in context.Job.Where(x => x.IsActive).ToList())
            job.IsActive = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        var result = await _sut.GetShortagePay(new ShortagePayQueryModel { Profession = "anesthesiology" });

        Assert.Equal(0, result.States.Single(x => x.StateAbbr == "TX").DemoPostings);
    }

    [Fact]
    public async Task GetShortagePay_ACredentialProfessionCountsByCredentialAlone()
    {
        AddPostings(2, "NP", "family-practice", "TX");
        AddPostings(1, "DNP", "psychiatry", "TX");

        var result = await _sut.GetShortagePay(new ShortagePayQueryModel { Profession = "nurse-practitioners" });

        Assert.Equal(3, result.States.Single(x => x.StateAbbr == "TX").DemoPostings);
    }

    [Fact]
    public async Task GetShortagePay_CarriesRealAdequacyAndWage_AndANoteWhereTheWageIsNotPublished()
    {
        var result = await _sut.GetShortagePay(new ShortagePayQueryModel { Profession = "anesthesiology" });

        Assert.Equal(2025, result.WageYear);
        Assert.Contains("29-1211", result.WageOccupation);
        Assert.Equal(0.28m, Math.Round(result.States.Single(x => x.StateAbbr == "ID").Adequacy!.Value, 2));

        // BLS prints no median where wages are top-coded; the dot has no wage, and says why. Never zero.
        var blanks = result.States.Where(x => x.MedianAnnualWage is null).ToList();
        Assert.NotEmpty(blanks);
        Assert.All(blanks, s => Assert.False(string.IsNullOrEmpty(s.WageNote)));
        Assert.DoesNotContain(result.States, s => s.MedianAnnualWage == 0m || s.Adequacy == 0m);
        Assert.Contains(result.Sources, s => s.Key == "bls-oews");
        Assert.Contains(result.Sources, s => s.Key == "hrsa-projections");
    }

    [Fact]
    public async Task GetShortagePay_NeedsAKnownProfession()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetShortagePay(new ShortagePayQueryModel()));
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetShortagePay(new ShortagePayQueryModel { Profession = "astrology" }));
    }
}
