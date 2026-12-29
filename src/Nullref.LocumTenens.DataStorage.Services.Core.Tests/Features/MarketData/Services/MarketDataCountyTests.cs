using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketData.Services;

/// <summary>County shortage areas, the per-job location insight, and the shortage-area badge and filter on job search.</summary>
public class MarketDataCountyTests : MarketDataTestBase
{
    // Pinned against shortage_area_county.csv (primary care unless said otherwise):
    // Bastrop-style whole-county geographic designation, score 15.
    private const string WholeTexasFips = "48009";
    // A geographic designation covering only tracts or subdivisions, score 14.
    private const string PartialTexasFips = "48381";
    // Only a population-group or facility designation (score 11): the county HRSA calls underserved but not geographic.
    // Its MENTAL health designation is geographic, whole county, score 17 (max 18 from a population group).
    private const string OtherOnlyTexasFips = "48001";
    // Bell County TX has none.
    private const string UndesignatedTexasFips = "48053";

    private readonly MarketDataService _sut;
    private readonly JobService _jobs;

    public MarketDataCountyTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<MarketDataService>();
        _jobs = GetService<JobService>(new FakeLocationLookupService());
    }

    private string AddJobInCounty(string? fips, string disciplineCode = "Physician", string specialtySlug = "anesthesiology")
    {
        var discipline = context.Discipline.AsNoTracking().First(x => x.Code == disciplineCode);
        var specialty = context.Specialty.AsNoTracking().First(x => x.Slug == specialtySlug);
        var job = AddJob(Facility.Id, specialtyId: specialty.Id, disciplineId: discipline.Id);
        job.StateId = StateByAbbr("TX").Id;
        job.CountyFips = fips;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return job.ReferenceId;
    }

    // ---------------------------------------------------------------------------------- county shortage

    [Fact]
    public async Task GetCountyShortage_ListsEveryCountyOfTheState_WithItsDesignation()
    {
        var result = await _sut.GetCountyShortage(new CountyShortageQueryModel { State = "texas" });

        Assert.Equal("TX", result.StateAbbr);
        Assert.Equal(ShortageDisciplineConstants.Primary, result.Discipline);
        Assert.Equal(254, result.CountyCount);
        Assert.Equal(result.CountyCount, result.Counties.Count);
        Assert.Equal(237, result.DesignatedCount);
        Assert.Equal(121, result.GeographicCount);
        Assert.Equal(113, result.GeographicWholeCount);
        Assert.Equal(116, result.OtherOnlyCount);
        Assert.Equal(result.DesignatedCount, result.GeographicCount + result.OtherOnlyCount);

        var whole = result.Counties.Single(x => x.CountyFips == WholeTexasFips);
        Assert.True(whole.IsGeographic);
        Assert.Equal(15, whole.GeographicScore);
        Assert.Equal(ShortageCoverageConstants.Whole, whole.Coverage);

        var partial = result.Counties.Single(x => x.CountyFips == PartialTexasFips);
        Assert.Equal(ShortageCoverageConstants.Partial, partial.Coverage);
        Assert.Equal(14, partial.GeographicScore);

        var anderson = result.Counties.Single(x => x.CountyFips == OtherOnlyTexasFips);
        Assert.True(anderson.IsDesignated);
        Assert.False(anderson.IsGeographic);
        Assert.Null(anderson.GeographicScore);
        Assert.Null(anderson.Coverage);
        Assert.Equal(11, anderson.OtherScore);
        Assert.Equal(11, anderson.MaxScore);

        var bell = result.Counties.Single(x => x.CountyFips == UndesignatedTexasFips);
        Assert.False(bell.IsDesignated);
        Assert.Null(bell.MaxScore);
    }

    [Fact]
    public async Task GetCountyShortage_AcceptsTheAbbreviation_AndOtherDisciplines()
    {
        var dental = await _sut.GetCountyShortage(new CountyShortageQueryModel { State = "tx", Discipline = ShortageDisciplineConstants.Dental });
        var mental = await _sut.GetCountyShortage(new CountyShortageQueryModel { State = "TX", Discipline = ShortageDisciplineConstants.Mental });

        Assert.Equal(ShortageDisciplineConstants.Dental, dental.Discipline);
        Assert.Equal(18, dental.Counties.Single(x => x.CountyFips == OtherOnlyTexasFips).OtherScore);
        Assert.False(dental.Counties.Single(x => x.CountyFips == OtherOnlyTexasFips).IsGeographic);
        var andersonMental = mental.Counties.Single(x => x.CountyFips == OtherOnlyTexasFips);
        Assert.True(andersonMental.IsGeographic);
        Assert.Equal(17, andersonMental.GeographicScore);
        Assert.Equal(18, andersonMental.MaxScore);
    }

    [Fact]
    public async Task GetCountyShortage_ListsTheSources_AndTheCaveat()
    {
        var result = await _sut.GetCountyShortage(new CountyShortageQueryModel { State = "TX" });

        Assert.Contains(result.Sources, s => s.Key == "hrsa-hpsa");
        Assert.Contains(result.Sources, s => s.Key == "census-county");
        Assert.Contains("confirm", result.Caveat);
        Assert.Contains("geographic", result.Caveat);
    }

    [Fact]
    public async Task GetCountyShortage_CountsDemoPostings_PerCounty()
    {
        AddJobInCounty(OtherOnlyTexasFips);
        AddJobInCounty(OtherOnlyTexasFips);
        AddJobInCounty(UndesignatedTexasFips);

        var result = await _sut.GetCountyShortage(new CountyShortageQueryModel { State = "TX" });

        Assert.Equal(2, result.Counties.Single(x => x.CountyFips == OtherOnlyTexasFips).DemoPostings);
        Assert.Equal(1, result.Counties.Single(x => x.CountyFips == UndesignatedTexasFips).DemoPostings);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("atlantis")]
    public async Task GetCountyShortage_RefusesAMissingOrUnknownState(string? state)
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetCountyShortage(new CountyShortageQueryModel { State = state }));
    }

    // ---------------------------------------------------------------------------------- location insight

    [Fact]
    public async Task GetLocationInsight_ExplainsTheCountyOfAJob()
    {
        var referenceId = AddJobInCounty(OtherOnlyTexasFips);

        var result = await _sut.GetLocationInsight(new LocationInsightQueryModel { JobReferenceId = referenceId });

        Assert.Equal(OtherOnlyTexasFips, result.CountyFips);
        Assert.Equal("TX", result.StateAbbr);
        Assert.False(string.IsNullOrWhiteSpace(result.CountyName));
        Assert.Contains(result.Shortages, x => x.Discipline == ShortageDisciplineConstants.Primary && x.OtherScore == 11 && x.GeographicScore == null);
        Assert.Contains(result.Shortages, x => x.Discipline == ShortageDisciplineConstants.Mental && x.GeographicScore == 17 && x.Coverage == ShortageCoverageConstants.Whole);
        Assert.Equal("Rural", result.RuralStatus);
        Assert.Equal("anesthesiology", result.Profession);
        Assert.NotNull(result.StateOutlook);
        Assert.Contains(result.Sources, s => s.Key == "hrsa-hpsa");
    }

    [Fact]
    public async Task GetLocationInsight_AcceptsTheJobPrefix()
    {
        var referenceId = AddJobInCounty(OtherOnlyTexasFips);

        var result = await _sut.GetLocationInsight(new LocationInsightQueryModel { JobReferenceId = "job-" + referenceId });

        Assert.Equal(referenceId, result.JobReferenceId);
    }

    [Fact]
    public async Task GetLocationInsight_ForAJobWithNoCounty_SaysNothingAboutShortages()
    {
        var referenceId = AddJobInCounty(null);

        var result = await _sut.GetLocationInsight(new LocationInsightQueryModel { JobReferenceId = referenceId });

        Assert.Null(result.CountyFips);
        Assert.Null(result.CountyName);
        Assert.Empty(result.Shortages);
        Assert.Null(result.MedianGrossRent);
    }

    [Fact]
    public async Task GetLocationInsight_ForAProfessionOutsideTheMap_HasNoOutlook()
    {
        var codes = context.Discipline.AsNoTracking().ToDictionary(x => x.Id, x => x.Code);
        var specialty = context.Specialty.AsNoTracking().AsEnumerable()
            .First(x => MarketProfessionMap.FindForPosting(codes[x.DisciplineId], x.Slug) == null);
        var referenceId = AddJobInCounty(OtherOnlyTexasFips, codes[specialty.DisciplineId], specialty.Slug);

        var result = await _sut.GetLocationInsight(new LocationInsightQueryModel { JobReferenceId = referenceId });

        Assert.Null(result.Profession);
        Assert.Null(result.StateOutlook);
    }

    [Fact]
    public async Task GetLocationInsight_RefusesABlankReference_AndNotFoundForAnUnknownJob()
    {
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetLocationInsight(new LocationInsightQueryModel { JobReferenceId = " " }));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetLocationInsight(new LocationInsightQueryModel { JobReferenceId = "ZZZZZZZZ" }));
    }

    // ---------------------------------------------------------------------------------- job search

    [Fact]
    public async Task JobSearch_FlagsAJobInAGeographicPrimaryCareShortageCounty_WholeOrPartial()
    {
        var whole = AddJobInCounty(WholeTexasFips);
        var partial = AddJobInCounty(PartialTexasFips);

        var result = await _jobs.Get(new JobListQueryModel { PageSize = 500 });

        var a = result.Items.Single(x => x.ReferenceId == whole);
        Assert.True(a.InPrimaryCareShortageArea);
        Assert.Equal(15, a.PrimaryCareShortageScore);
        Assert.Equal(ShortageCoverageConstants.Whole, a.PrimaryCareShortageCoverage);
        var b = result.Items.Single(x => x.ReferenceId == partial);
        Assert.True(b.InPrimaryCareShortageArea);
        Assert.Equal(ShortageCoverageConstants.Partial, b.PrimaryCareShortageCoverage);
    }

    [Fact]
    public async Task JobSearch_DoesNotFlagAJobWhoseCountyHasOnlyAPopulationGroupOrFacilityDesignation()
    {
        var otherOnly = AddJobInCounty(OtherOnlyTexasFips);
        var none = AddJobInCounty(UndesignatedTexasFips);

        var result = await _jobs.Get(new JobListQueryModel { PageSize = 500 });

        var flagged = result.Items.Single(x => x.ReferenceId == otherOnly);
        Assert.False(flagged.InPrimaryCareShortageArea);
        Assert.Null(flagged.PrimaryCareShortageScore);
        Assert.Null(flagged.PrimaryCareShortageCoverage);
        Assert.False(result.Items.Single(x => x.ReferenceId == none).InPrimaryCareShortageArea);
    }

    [Fact]
    public async Task JobSearch_ShortageAreaFilter_KeepsJobsInAGeographicCounty_WholeAndPartial()
    {
        var whole = AddJobInCounty(WholeTexasFips);
        var partial = AddJobInCounty(PartialTexasFips);
        AddJobInCounty(OtherOnlyTexasFips);
        AddJobInCounty(UndesignatedTexasFips);
        AddJobInCounty(null);

        var result = await _jobs.Get(new JobListQueryModel { ShortageArea = true, PageSize = 500 });

        Assert.Equal(new[] { whole, partial }.Order(), result.Items.Select(x => x.ReferenceId).Order());
    }

    [Fact]
    public async Task JobSearch_ShortageAreaFilterOff_DoesNotNarrow()
    {
        AddJobInCounty(WholeTexasFips);
        AddJobInCounty(null);

        var result = await _jobs.Get(new JobListQueryModel { ShortageArea = false, PageSize = 500 });

        Assert.Equal(2, result.TotalItems);
    }
}
