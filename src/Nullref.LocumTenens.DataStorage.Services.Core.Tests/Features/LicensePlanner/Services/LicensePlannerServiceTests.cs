using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.LicensePlanner.Services;

/// <summary>
/// The database-backed half of the License Planner: loading the reference rows, the caller's own
/// license rows and home state, and mapping the engine's answer. The rules themselves are in
/// <c>LicensePlannerEngineTests</c>; these tests prove the service feeds the engine the right
/// rows.
/// </summary>
/// <remarks>
/// The real taxonomy (disciplines, states) comes from the base fixture. The compacts, members and
/// requirement rows are curated reference data the minimal seed does not carry, so each test
/// builds the few it needs; the constructor clears any that a seed did add so a test only ever
/// sees its own.
/// </remarks>
public class LicensePlannerServiceTests : TestBase
{
    private readonly LicensePlannerService _sut;
    private readonly DbEntity.Discipline _nurse;
    private readonly DbEntity.Discipline _psychologist;
    private readonly DbEntity.State _texas;
    private readonly DbEntity.State _florida;
    private readonly DbEntity.State _california;

    public LicensePlannerServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        context.LicensureCompactMember.RemoveRange(context.LicensureCompactMember.ToList());
        context.LicensureCompactDiscipline.RemoveRange(context.LicensureCompactDiscipline.ToList());
        context.LicensureCompact.RemoveRange(context.LicensureCompact.ToList());
        context.StateLicensingRequirement.RemoveRange(context.StateLicensingRequirement.ToList());
        context.SaveChanges();

        var disciplines = context.Discipline.AsNoTracking().OrderBy(x => x.Name).Take(2).ToList();
        _nurse = disciplines[0];
        _psychologist = disciplines[1];
        _texas = context.State.AsNoTracking().First(x => x.Abbr == "TX");
        _florida = context.State.AsNoTracking().First(x => x.Abbr == "FL");
        _california = context.State.AsNoTracking().First(x => x.Abbr == "CA");
        context.ChangeTracker.Clear();

        _sut = GetService<LicensePlannerService>();
    }

    // ---------------------------------------------------------------------------------- Evaluate

    [Fact]
    public async Task Evaluate_ReturnsOneResultPerState_OrderedByName_ForTheCredential()
    {
        // Arrange
        var query = Query(_nurse, held: ["TX"]);

        // Act
        var result = await _sut.Evaluate(query);

        // Assert
        Assert.Equal(_nurse.Slug, result.DisciplineSlug);
        Assert.Equal(_nurse.Name, result.DisciplineName);
        Assert.Equal(context.State.Count(), result.Results.Count);
        Assert.Equal(result.Results.Select(x => x.StateName).OrderBy(x => x, StringComparer.Ordinal), result.Results.Select(x => x.StateName));
    }

    [Fact]
    public async Task Evaluate_TheHeldStates_AreAlreadyLicensed_WhateverTheCase()
    {
        var result = await _sut.Evaluate(Query(_nurse, held: [" tx "]));

        Assert.Equal(LicensePathConstants.AlreadyLicensed, PathFor(result, "TX"));
    }

    [Fact]
    public async Task Evaluate_AnUnknownStateAbbreviation_IsIgnored()
    {
        var result = await _sut.Evaluate(Query(_nurse, held: ["ZZ"]));

        Assert.DoesNotContain(result.Results, x => x.Path == LicensePathConstants.AlreadyLicensed);
    }

    [Fact]
    public async Task Evaluate_AMultistateCompactFromTheHomeState_CoversTheOtherIssuingMembers()
    {
        // Arrange
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));
        AddRequirement(_florida, _nurse, fee: 110m);

        // Act
        var result = await _sut.Evaluate(Query(_nurse, held: ["TX"], home: "TX"));

        // Assert
        var florida = result.Results.Single(x => x.StateAbbr == "FL");
        Assert.Equal(LicensePathConstants.CoveredByMultistate, florida.Path);
        Assert.Equal("T-NLC", florida.CompactCode);
        Assert.Equal("TX", result.HomeStateAbbr);
        Assert.Equal(110m, florida.Requirement!.ApplicationFeeUsd);
    }

    [Fact]
    public async Task Evaluate_ACompactMemberThatIsNotIssuing_IsNotARoute()
    {
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Enacted));

        var result = await _sut.Evaluate(Query(_nurse, held: ["TX"], home: "TX"));

        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "FL"));
    }

    [Fact]
    public async Task Evaluate_OnlyUsesCompactsThatCoverTheCredential()
    {
        // Arrange: the compact covers nurses, and the visitor is a psychologist.
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));

        // Act
        var result = await _sut.Evaluate(Query(_psychologist, held: ["TX"], home: "TX"));

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "FL"));
    }

    [Fact]
    public async Task Evaluate_WithoutAHomeState_SaysACompactRouteIsPossible_ButNeverClaimsOne()
    {
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));

        var result = await _sut.Evaluate(Query(_nurse, held: ["TX"]));

        var florida = result.Results.Single(x => x.StateAbbr == "FL");
        Assert.Equal(LicensePathConstants.StandardApplication, florida.Path);
        Assert.True(florida.PossibleIfHomeStateIsMember);
        Assert.Null(result.HomeStateAbbr);
    }

    [Fact]
    public async Task Evaluate_AStandardApplication_CarriesTheRequirementAndItsAsOfDate()
    {
        AddRequirement(_florida, _nurse, fee: 250m, daysLow: 30, daysHigh: 60);

        var result = await _sut.Evaluate(Query(_nurse));

        var florida = result.Results.Single(x => x.StateAbbr == "FL");
        Assert.Equal(250m, florida.Requirement!.ApplicationFeeUsd);
        Assert.Equal(30, florida.Requirement.TypicalProcessingDaysLow);
        Assert.Equal(60, florida.Requirement.TypicalProcessingDaysHigh);
        Assert.Equal(new LocalDate(2026, 5, 5), florida.AsOfDate);
    }

    [Fact]
    public async Task Evaluate_AStateWithNoRequirementRow_HasNoRequirement_NotAZeroFee()
    {
        var result = await _sut.Evaluate(Query(_nurse));

        var florida = result.Results.Single(x => x.StateAbbr == "FL");
        Assert.Equal(LicensePathConstants.StandardApplication, florida.Path);
        Assert.Null(florida.Requirement);
        Assert.Null(florida.AsOfDate);
    }

    [Fact]
    public async Task Evaluate_ALocationThatIsNotLicensed_IsNotAvailable()
    {
        // Arrange
        var wyoming = context.State.First(x => x.Abbr == "WY");
        wyoming.IsJobLocation = false;
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        var result = await _sut.Evaluate(Query(_nurse));

        // Assert
        Assert.Equal(LicensePathConstants.NotAvailable, PathFor(result, "WY"));
    }

    [Fact]
    public async Task Evaluate_AnUnknownCredential_IsNotFound()
    {
        var query = Query(_nurse);
        query.DisciplineSlug = "no-such-credential";

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Evaluate(query));
    }

    [Fact]
    public async Task Evaluate_StoresNothing()
    {
        var licensesBefore = context.ClinicianStateLicense.Count();

        await _sut.Evaluate(Query(_nurse, held: ["TX", "FL"], home: "TX"));

        Assert.Equal(licensesBefore, context.ClinicianStateLicense.Count());
        Assert.Empty(context.ClinicianLicensePlan.ToList());
    }

    // -------------------------------------------------------------------------------- GetCompacts

    [Fact]
    public async Task GetCompacts_WithoutADiscipline_ListsEveryCompact_OrderedByName()
    {
        AddCompact("T-PSY", CompactKindConstants.PracticePrivilege, [_psychologist], (_texas, CompactMemberStatusConstants.Issuing));
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse], (_texas, CompactMemberStatusConstants.Issuing));

        var result = await _sut.GetCompacts(null);

        Assert.Equal(new[] { "T-NLC", "T-PSY" }, result.Items.Select(x => x.Code));
    }

    [Fact]
    public async Task GetCompacts_WithADiscipline_ReturnsOnlyTheCompactsCoveringIt()
    {
        AddCompact("T-PSY", CompactKindConstants.PracticePrivilege, [_psychologist], (_texas, CompactMemberStatusConstants.Issuing));
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse], (_texas, CompactMemberStatusConstants.Issuing));
        AddCompact("T-BOTH", CompactKindConstants.ExpeditedLicense, [_nurse, _psychologist], (_texas, CompactMemberStatusConstants.Issuing));

        var result = await _sut.GetCompacts(_nurse.Slug);

        Assert.Equal(new[] { "T-BOTH", "T-NLC" }.OrderBy(x => x), result.Items.Select(x => x.Code).OrderBy(x => x));
        Assert.DoesNotContain(result.Items, x => x.Code == "T-PSY");
    }

    [Fact]
    public async Task GetCompacts_AnUnknownDiscipline_ReturnsNothing()
    {
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse], (_texas, CompactMemberStatusConstants.Issuing));

        var result = await _sut.GetCompacts("no-such-credential");

        Assert.Empty(result.Items);
    }

    [Fact]
    public async Task GetCompacts_ListsEveryMemberWithItsStatus_AndTheCredentialSlugs()
    {
        // Arrange
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse, _psychologist],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Implementing));

        // Act
        var compact = (await _sut.GetCompacts(null)).Items.Single();

        // Assert
        Assert.Equal(CompactKindConstants.MultistateLicense, compact.Kind);
        Assert.Equal(new[] { _nurse.Slug, _psychologist.Slug }.OrderBy(x => x), compact.DisciplineSlugs);
        Assert.Equal(2, compact.Members.Count);
        Assert.Equal(CompactMemberStatusConstants.Implementing, compact.Members.Single(x => x.StateAbbr == "FL").Status);
        Assert.Equal(CompactMemberStatusConstants.Issuing, compact.Members.Single(x => x.StateAbbr == "TX").Status);
    }

    // ----------------------------------------------------------------------------- GetRequirement

    [Fact]
    public async Task GetRequirement_ReturnsTheRow_WithTheCompactRoutesIntoThatState()
    {
        // Arrange
        AddRequirement(_florida, _nurse, fee: 110m);
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));
        AddCompact("T-ELSEWHERE", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_california, CompactMemberStatusConstants.Issuing));
        AddCompact("T-PSY", CompactKindConstants.PracticePrivilege, [_psychologist],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));

        // Act
        var result = await _sut.GetRequirement(_nurse.Slug, _florida.Slug);

        // Assert
        Assert.Equal(110m, result.ApplicationFeeUsd);
        Assert.Equal(new[] { "T-NLC" }, result.CompactRoutes.Select(x => x.Code));
    }

    [Fact]
    public async Task GetRequirement_NoRowForThatStateAndCredential_IsNotFound()
    {
        AddRequirement(_florida, _psychologist, fee: 110m);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetRequirement(_nurse.Slug, _florida.Slug));
    }

    [Fact]
    public async Task GetRequirement_AnUnknownStateOrCredential_IsNotFound()
    {
        AddRequirement(_florida, _nurse, fee: 110m);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetRequirement(_nurse.Slug, "no-such-state"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetRequirement("no-such-credential", _florida.Slug));
    }

    // ----------------------------------------------------------------------------------- GetMine

    [Fact]
    public async Task GetMine_ReadsTheCallersLicenseRows_AndHomeState()
    {
        // Arrange
        SetUpClinician(home: _texas, discipline: _nurse);
        AddLicense(Clinician.Id, _texas, _nurse);
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));
        SignInAs(Clinician.Id);

        // Act
        var result = await _sut.GetMine(null);

        // Assert
        Assert.Equal(_nurse.Slug, result.DisciplineSlug);
        Assert.Equal("TX", result.HomeStateAbbr);
        Assert.Equal(LicensePathConstants.AlreadyLicensed, PathFor(result, "TX"));
        Assert.Equal(LicensePathConstants.CoveredByMultistate, PathFor(result, "FL"));
    }

    [Fact]
    public async Task GetMine_ExpiredAndInactiveRows_DoNotCount()
    {
        // Arrange
        SetUpClinician(home: _texas, discipline: _nurse);
        AddLicense(Clinician.Id, _texas, _nurse, expires: DateTime.UtcNow.AddDays(-5));
        AddLicense(Clinician.Id, _florida, _nurse, isActive: false);
        SignInAs(Clinician.Id);

        // Act
        var result = await _sut.GetMine(null);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "TX"));
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "FL"));
    }

    [Fact]
    public async Task GetMine_AParsedRowWithNoCredential_DoesNotCount()
    {
        SetUpClinician(home: _texas, discipline: _nurse);
        AddLicense(Clinician.Id, _texas, discipline: null);
        SignInAs(Clinician.Id);

        var result = await _sut.GetMine(null);

        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "TX"));
    }

    [Fact]
    public async Task GetMine_AnotherCliniciansRows_AreIgnored()
    {
        SetUpClinician(home: _texas, discipline: _nurse);
        AddLicense(AddClinician().Id, _texas, _nurse);
        SignInAs(Clinician.Id);

        var result = await _sut.GetMine(null);

        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "TX"));
    }

    [Fact]
    public async Task GetMine_AnExplicitCredential_OverridesTheProfilesOne()
    {
        // Arrange: licensed as a nurse, planning as a psychologist.
        SetUpClinician(home: _texas, discipline: _nurse);
        AddLicense(Clinician.Id, _texas, _nurse);
        SignInAs(Clinician.Id);

        // Act
        var result = await _sut.GetMine(_psychologist.Slug);

        // Assert
        Assert.Equal(_psychologist.Slug, result.DisciplineSlug);
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "TX"));
    }

    [Fact]
    public async Task GetMine_WithNoLicenseRows_FallsBackToTheProfilesLicensedStates()
    {
        // Arrange
        SetUpClinician(home: _texas, discipline: _nurse, licensedStateAbbrs: ["FL"]);
        SignInAs(Clinician.Id);

        // Act
        var result = await _sut.GetMine(null);

        // Assert
        Assert.Equal(LicensePathConstants.AlreadyLicensed, PathFor(result, "FL"));
    }

    [Fact]
    public async Task GetMine_WithLicenseRows_IgnoresTheProfilesAbbreviationList()
    {
        // Arrange
        SetUpClinician(home: _texas, discipline: _nurse, licensedStateAbbrs: ["CA"]);
        AddLicense(Clinician.Id, _texas, _nurse);
        SignInAs(Clinician.Id);

        // Act
        var result = await _sut.GetMine(null);

        // Assert
        Assert.Equal(LicensePathConstants.AlreadyLicensed, PathFor(result, "TX"));
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(result, "CA"));
    }

    [Fact]
    public async Task GetMine_WithNoHomeState_HasNoHomeStateAndOnlyPossibleCompactRoutes()
    {
        // Arrange
        SetUpClinician(home: null, discipline: _nurse);
        AddLicense(Clinician.Id, _texas, _nurse);
        AddCompact("T-NLC", CompactKindConstants.MultistateLicense, [_nurse],
            (_texas, CompactMemberStatusConstants.Issuing), (_florida, CompactMemberStatusConstants.Issuing));
        SignInAs(Clinician.Id);

        // Act
        var result = await _sut.GetMine(null);

        // Assert
        var florida = result.Results.Single(x => x.StateAbbr == "FL");
        Assert.Null(result.HomeStateAbbr);
        Assert.Equal(LicensePathConstants.StandardApplication, florida.Path);
        Assert.True(florida.PossibleIfHomeStateIsMember);
    }

    [Fact]
    public async Task GetMine_WithoutAnyCredential_ThrowsValidation()
    {
        // Arrange: the profile names no credential and the caller passed none.
        SetUpClinician(home: _texas, discipline: null);
        SignInAs(Clinician.Id);

        // Act / Assert
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetMine(null));
        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.GetMine("  "));
    }

    [Fact]
    public async Task GetMine_ForACallerWhoIsNotAClinician_IsNotFound()
    {
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetMine(_nurse.Slug));
    }

    // --------------------------------------------------------------------------------- helpers

    private static LicensePlanQueryModel Query(DbEntity.Discipline discipline, string[]? held = null, string? home = null)
        => new()
        {
            DisciplineSlug = discipline.Slug,
            HeldStateAbbrs = held ?? [],
            HomeStateAbbr = home,
        };

    private static LicensePathConstants PathFor(LicensePlanResultModel result, string abbr)
        => result.Results.Single(x => x.StateAbbr == abbr).Path;

    /// <summary>Points the fixture's clinician at a home state, credential and profile license list.</summary>
    private void SetUpClinician(
        DbEntity.State? home, DbEntity.Discipline? discipline, IReadOnlyList<string>? licensedStateAbbrs = null)
    {
        var clinician = context.Clinician.First(x => x.Id == Clinician.Id);
        clinician.StateId = home?.Id;
        clinician.DisciplineId = discipline?.Id;
        clinician.LicensedStateAbbrs = licensedStateAbbrs;
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private void AddLicense(
        Guid clinicianId, DbEntity.State state, DbEntity.Discipline? discipline,
        bool isActive = true, DateTime? expires = null)
    {
        context.ClinicianStateLicense.Add(new DbEntity.ClinicianStateLicense
        {
            ClinicianId = clinicianId,
            AutoGenerated = false,
            StateName = state.Name,
            StateId = state.Id,
            DisciplineId = discipline?.Id,
            IsActive = isActive,
            ExpireDate = expires,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private void AddCompact(
        string code, CompactKindConstants kind, DbEntity.Discipline[] disciplines,
        params (DbEntity.State State, CompactMemberStatusConstants Status)[] members)
    {
        context.LicensureCompact.Add(new DbEntity.LicensureCompact
        {
            Code = code,
            Name = $"{code} compact",
            Kind = kind,
            OfficialUrl = "https://example.test/compact",
            SourceUrl = "https://example.test/compact-source",
            AsOfDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            DisciplineList = disciplines.Select(x => new DbEntity.LicensureCompactDiscipline { DisciplineId = x.Id }).ToList(),
            MemberList = members.Select(x => new DbEntity.LicensureCompactMember
            {
                StateId = x.State.Id,
                Status = x.Status,
                SourceUrl = "https://example.test/member",
                AsOfDate = new DateTime(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc),
            }).ToList(),
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }

    private void AddRequirement(
        DbEntity.State state, DbEntity.Discipline discipline,
        decimal? fee = null, int? daysLow = null, int? daysHigh = null)
    {
        context.StateLicensingRequirement.Add(new DbEntity.StateLicensingRequirement
        {
            StateId = state.Id,
            DisciplineId = discipline.Id,
            BoardName = $"{state.Name} Board",
            BoardUrl = "https://example.test/board",
            ApplicationFeeUsd = fee,
            TypicalProcessingDaysLow = daysLow,
            TypicalProcessingDaysHigh = daysHigh,
            SourceUrl = "https://example.test/requirement",
            AsOfDate = new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc),
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
