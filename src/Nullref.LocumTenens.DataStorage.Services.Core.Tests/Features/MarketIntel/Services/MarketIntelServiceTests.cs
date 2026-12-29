using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Utilities;
using Nullref.NpiData.ApiClient;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.MarketIntel.Services;

public class MarketIntelServiceTests : TestBase
{
    private readonly FakeNpiDataGateway _gateway = new();
    private readonly MarketIntelService _sut;

    public MarketIntelServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<MarketIntelService>(_gateway);
    }

    private Guid SpecialtyId(string slug) => context.Specialty.AsNoTracking().Single(x => x.Slug == slug).Id;

    private static string StoredJson(double? retirement = 0.3, double? known = 0.67)
        => new BriefPayload(58365, 17.17, 12.0, 10.0, retirement, known, 19, 300, "NPI registry").ToJson();

    private async Task Store(string registrySlug, string state, string json, DateTime? at = null)
    {
        context.NpiMarketSnapshot.Add(new DbEntity.NpiMarketSnapshot
        {
            RegistrySlug = registrySlug, State = state, Payload = json, RefreshedAt = at ?? DateTime.UtcNow,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task GetBrief_ForASpecialtyWithNoRegistryPairing_IsUnavailable_AndSaysWhy()
    {
        var unmapped = context.Specialty.AsNoTracking().AsEnumerable()
            .First(x => NpiSpecialtyMap.RegistrySlugFor(x.Slug) is null);

        var brief = await _sut.GetBrief(new MarketBriefQueryModel { SpecialtySlug = unmapped.Slug });

        Assert.False(brief.Available);
        Assert.Contains("No matching specialty", brief.Note);
    }

    [Fact]
    public async Task GetBrief_BeforeTheFirstRefresh_IsUnavailable_WithoutCallingTheRegistry()
    {
        var brief = await _sut.GetBrief(new MarketBriefQueryModel { SpecialtySlug = "anesthesiology" });

        Assert.False(brief.Available);
        Assert.Contains("not been loaded", brief.Note);
    }

    [Fact]
    public async Task GetBrief_ReadsTheStoredSnapshot_AndCountsOurOpenJobs()
    {
        await Store("anesthesiology", "", StoredJson());
        AddJob(Facility.Id, specialtyId: SpecialtyId("anesthesiology"));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var brief = await _sut.GetBrief(new MarketBriefQueryModel { SpecialtySlug = "anesthesiology" });

        Assert.True(brief.Available);
        Assert.Equal(58365, brief.ProviderCount);
        Assert.Equal(17.17m, brief.Per100k);
        Assert.True(brief.OpenJobs >= 1);
        Assert.NotNull(brief.RefreshedTimestamp);
        Assert.Empty(_gateway.Verified);
    }

    [Fact]
    public async Task GetBrief_WithLowGraduationYearCoverage_CarriesACaveat()
    {
        await Store("anesthesiology", "", StoredJson(known: 0.2));

        var brief = await _sut.GetBrief(new MarketBriefQueryModel { SpecialtySlug = "anesthesiology" });

        Assert.True(brief.Available);
        Assert.Contains("rough guide", brief.Note);
    }

    [Fact]
    public async Task GetBrief_ForAnUnknownSpecialty_IsNotFound()
        => await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetBrief(new MarketBriefQueryModel { SpecialtySlug = "no-such-thing" }));

    [Fact]
    public async Task GetTargets_IsForSiteAdminsOnly()
    {
        SignInAs(Clinician.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetTargets(new MarketTargetsQueryModel { SpecialtySlug = "anesthesiology", State = "TX" }));
    }

    [Fact]
    public async Task GetTargets_ForASiteAdmin_ReturnsTheRegistryEmployers_AndEmptyOnAnOutage()
    {
        var seat = await context.FacilityUser.SingleAsync(x => x.Id == FacilityUser.Id);
        seat.IsSiteAdmin = true;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        SignInAs(FacilityUser.Id);
        var query = new MarketTargetsQueryModel { SpecialtySlug = "anesthesiology", State = "tx", Count = 5 };

        _gateway.Employers = [new OrganizationListModel { Npi = "1111111111", Name = "Acme Anesthesia", City = "Austin", State = "TX", ClinicianCount = 42 }];
        var hit = await _sut.GetTargets(query);
        Assert.Single(hit.Items);
        Assert.Equal(42, hit.Items[0].ClinicianCount);

        _gateway.Employers = null;
        Assert.Empty((await _sut.GetTargets(query)).Items);
    }

    [Fact]
    public async Task RefreshBriefs_WhenTheRegistryFails_KeepsTheOldSnapshot()
    {
        AddJob(Facility.Id, specialtyId: SpecialtyId("anesthesiology"));
        await context.SaveChangesAsync();
        var state = context.State.AsNoTracking().OrderBy(x => x.Name).First(x => x.IsJobLocation).Abbr;
        await Store("anesthesiology", state, StoredJson(), DateTime.UtcNow.AddDays(-30));
        _gateway.Brief = null;

        var answered = await _sut.RefreshBriefs(5, TimeSpan.FromDays(7));

        Assert.Equal(0, answered);
        var row = await context.NpiMarketSnapshot.AsNoTracking().SingleAsync();
        Assert.True(row.RefreshedAt < DateTime.UtcNow.AddDays(-29));
    }

    [Fact]
    public async Task RefreshBriefs_LeavesAFreshSnapshotAlone()
    {
        AddJob(Facility.Id, specialtyId: SpecialtyId("anesthesiology"));
        await context.SaveChangesAsync();
        var state = context.State.AsNoTracking().OrderBy(x => x.Name).First(x => x.IsJobLocation).Abbr;
        await Store("anesthesiology", state, StoredJson(), DateTime.UtcNow.AddHours(-1));
        _gateway.Brief = null;

        Assert.Equal(0, await _sut.RefreshBriefs(5, TimeSpan.FromDays(7)));
    }

    // ---------------------------------------------------------------------------------- buyer targets (D9)

    private async Task MakeSiteAdmin()
    {
        var seat = await context.FacilityUser.SingleAsync(x => x.Id == FacilityUser.Id);
        seat.IsSiteAdmin = true;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        SignInAs(FacilityUser.Id);
    }

    private async Task Hospital(string ccn, string name, string city, decimal? contract, decimal? salaries, int? beds = 100, string setting = "Urban", string? medicare = null)
    {
        var tx = await context.State.AsNoTracking().SingleAsync(x => x.Abbr == "TX");
        context.HospitalContractLabor.Add(new DbEntity.HospitalContractLabor
        {
            Ccn = ccn, Name = name, City = city, StateId = tx.Id, RuralUrban = setting, MedicareRuralClass = medicare ?? setting, Beds = beds,
            ContractLaborDirectCare = contract, TotalSalaries = salaries,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    private async Task Home(string number, decimal total, decimal contract, decimal days, string quarter = "2026Q2")
    {
        var tx = await context.State.AsNoTracking().SingleAsync(x => x.Abbr == "TX");
        context.NursingHomeStaffing.Add(new DbEntity.NursingHomeStaffing
        {
            ProviderNumber = number, Name = $"Home {number}", City = "Austin", StateId = tx.Id, Quarter = quarter,
            RnHours = total / 2, CnaHours = total / 2, RnContractHours = contract / 2, CnaContractHours = contract / 2, ResidentDays = days,
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
    }

    [Fact]
    public async Task GetBuyerTargets_IsForSiteAdminsOnly()
    {
        var query = new BuyerTargetsQueryModel { State = "TX" };

        SignOut();
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetBuyerTargets(query));
        SignInAs(Clinician.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetBuyerTargets(query));
        SignInAs(FacilityUser.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetBuyerTargets(query));
    }

    [Fact]
    public async Task GetBuyerTargets_ForADeactivatedSiteAdmin_IsForbidden()
    {
        await MakeSiteAdmin();
        var seat = await context.FacilityUser.SingleAsync(x => x.Id == FacilityUser.Id);
        seat.IsActive = false;
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX" }));
    }

    [Fact]
    public async Task GetBuyerTargets_RanksHospitalsByContractLaborDollars_AndABlankIsLast()
    {
        await MakeSiteAdmin();
        await Hospital("450001", "Small Spender", "Austin", 100m, 1000m, beds: 60, setting: "Rural");
        await Hospital("450002", "Big Spender", "Dallas", 900m, 3000m, beds: 400);
        await Hospital("450003", "None Claimed", "Waco", null, 2000m);

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "tx" });

        Assert.Equal(["Big Spender", "Small Spender", "None Claimed"], result.Hospitals.Select(x => x.Name));
        Assert.Equal(0.3m, result.Hospitals[0].ShareOfSalaries);
        Assert.Equal(400, result.Hospitals[0].Beds);
        Assert.True(result.Hospitals[1].IsRural);
        Assert.False(result.Hospitals[0].IsRural);
        Assert.Null(result.Hospitals[2].ContractLabor);
        Assert.Equal(0m, result.Hospitals[2].ShareOfSalaries);
        Assert.Equal(3, result.HospitalCount);
    }

    [Fact]
    public async Task GetBuyerTargets_RuralIsGeography_AndTheMedicareClassShowsOnlyWhereItDiffers()
    {
        await MakeSiteAdmin();
        await Hospital("490001", "Metro Reclassified", "Houston", 300m, 1000m, setting: "Urban", medicare: "Rural");
        await Hospital("490002", "Country Hospital", "Marfa", 200m, 1000m, setting: "Rural", medicare: "Rural");
        await Hospital("490003", "Rural Paid Urban", "Alpine", 100m, 1000m, setting: "Rural", medicare: "Urban");

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX" });

        var metro = result.Hospitals.Single(x => x.Ccn == "490001");
        Assert.False(metro.IsRural);
        Assert.Equal("Rural", metro.MedicareRuralClass);
        Assert.Null(result.Hospitals.Single(x => x.Ccn == "490002").MedicareRuralClass);
        Assert.True(result.Hospitals.Single(x => x.Ccn == "490003").IsRural);
        Assert.Equal("Urban", result.Hospitals.Single(x => x.Ccn == "490003").MedicareRuralClass);
    }

    [Fact]
    public async Task GetBuyerTargets_HonoursTheCount()
    {
        await MakeSiteAdmin();
        for (var i = 0; i < 4; i++) await Hospital($"46000{i}", $"Hospital {i}", "Austin", 100m + i, 1000m);

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX", Count = 2 });

        Assert.Equal(2, result.Hospitals.Count);
        Assert.Equal(4, result.HospitalCount);
    }

    [Fact]
    public async Task GetBuyerTargets_RanksNursingHomesByAgencyShare_AndSkipsTinyAndHourlessHomes()
    {
        await MakeSiteAdmin();
        await Home("675001", 1000m, 100m, 5000m);
        await Home("675002", 1000m, 400m, 5000m);
        await Home("675003", 1000m, 900m, 200m);          // too few resident days to rank
        await Home("675004", 0m, 0m, 5000m);              // no hours reported
        await Home("675005", 1000m, 800m, 5000m, "2025Q4"); // an older quarter

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX" });

        Assert.Equal("2026Q2", result.NursingHomeQuarter);
        Assert.Equal(["675002", "675001"], result.NursingHomes.Select(x => x.ProviderNumber));
        Assert.Equal(0.4m, result.NursingHomes[0].AgencyShare);
        Assert.Equal(2, result.NursingHomeCount);
    }

    [Fact]
    public async Task GetBuyerTargets_MergesByNormalisedNameCityAndStateOnly_AndReportsTheMatchRate()
    {
        await MakeSiteAdmin();
        await Hospital("470001", "St. Mary's Hospital & Clinics", "Fort Worth", 500m, 1000m);
        await Hospital("470002", "Lakeside Medical Center", "Austin", 400m, 1000m);
        await Hospital("470003", "Lakeside Medical Center", "Dallas", 300m, 1000m);
        _gateway.Employers =
        [
            new OrganizationListModel { Npi = "1111111111", Name = "ST MARYS HOSPITAL AND CLINICS", City = "FORT WORTH", State = "TX", ClinicianCount = 30 },
            new OrganizationListModel { Npi = "2222222222", Name = "Lakeside Medical Center Inc", City = "Austin", State = "TX", ClinicianCount = 12 },  // not the same words: no fuzzy match
            new OrganizationListModel { Npi = "3333333333", Name = "Lakeside Medical Center", City = "Houston", State = "TX", ClinicianCount = 8 },  // a different city
            new OrganizationListModel { Npi = "4444444444", Name = "Austin Anesthesia Group", City = "Austin", State = "TX", ClinicianCount = 5 },
        ];

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX", SpecialtySlug = "anesthesiology" });

        Assert.True(result.Merge.RegistryAvailable);
        Assert.Equal(4, result.Merge.EmployerCount);
        Assert.Equal(1, result.Merge.MatchedEmployerCount);
        Assert.Equal(0.25m, result.Merge.MatchRate);
        Assert.Equal(1, result.Merge.MatchedRankedHospitalCount);
        var matched = result.Hospitals.Single(x => x.MatchedNpi is not null);
        Assert.Equal("470001", matched.Ccn);
        Assert.Equal("1111111111", matched.MatchedNpi);
        Assert.Equal(30, matched.MatchedClinicianCount);
        Assert.Equal(["2222222222", "3333333333", "4444444444"], result.Merge.UnmatchedEmployers.Select(x => x.Npi).OrderBy(x => x));
    }

    [Fact]
    public async Task GetBuyerTargets_WhenTheRegistryDoesNotAnswer_StillRanksAndSaysNoMergeWasMade()
    {
        await MakeSiteAdmin();
        await Hospital("480001", "Only Hospital", "Austin", 100m, 1000m);
        _gateway.Employers = null;

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX", SpecialtySlug = "anesthesiology" });

        Assert.Single(result.Hospitals);
        Assert.False(result.Merge.RegistryAvailable);
        Assert.Null(result.Merge.MatchRate);
        Assert.Empty(result.Merge.UnmatchedEmployers);
    }

    [Fact]
    public async Task GetBuyerTargets_WithoutASpecialty_DoesNotCallTheRegistry()
    {
        await MakeSiteAdmin();
        _gateway.Employers = [new OrganizationListModel { Npi = "1", Name = "X", City = "Y", State = "TX", ClinicianCount = 1 }];

        var result = await _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "TX" });

        Assert.False(result.Merge.RegistryAvailable);
        Assert.Equal(0, result.Merge.EmployerCount);
    }

    [Fact]
    public async Task GetBuyerTargets_ForAnUnknownState_Is422()
    {
        await MakeSiteAdmin();
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetBuyerTargets(new BuyerTargetsQueryModel { State = "ZZ" }));
    }
}
