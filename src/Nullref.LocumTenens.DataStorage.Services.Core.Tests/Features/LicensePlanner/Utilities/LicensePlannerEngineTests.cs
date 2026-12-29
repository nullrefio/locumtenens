using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.LicensePlanner.Utilities;

/// <summary>
/// The License Planner's rules, tested as the pure function they are: no database, no clock (the
/// engine is handed "now"). Every compact route needs an Issuing home member, an Issuing target
/// member and a current license in the home state; anything short of that falls back to a
/// standard application.
/// </summary>
public class LicensePlannerEngineTests
{
    private static readonly DateTime Now = new(2026, 10, 24, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateTime Recent = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly Guid _discipline = Guid.NewGuid();
    private readonly PlannerState _texas = NewState("TX", "Texas");
    private readonly PlannerState _florida = NewState("FL", "Florida");
    private readonly PlannerState _california = NewState("CA", "California");

    // ------------------------------------------------------------------------------ the six paths

    [Fact]
    public void Evaluate_AnActiveUnexpiredLicense_IsAlreadyLicensed()
    {
        // Arrange
        var held = new[] { Held(_texas, expires: Now.AddYears(1)) };

        // Act
        var result = ResultFor(_texas, held, null, [], []);

        // Assert
        Assert.Equal(LicensePathConstants.AlreadyLicensed, result.Path);
        Assert.NotEmpty(result.Reasons);
    }

    [Fact]
    public void Evaluate_ALicenseWithNoExpiryDate_IsAlreadyLicensed()
    {
        var held = new[] { Held(_texas) };

        var result = ResultFor(_texas, held, null, [], []);

        Assert.Equal(LicensePathConstants.AlreadyLicensed, result.Path);
    }

    [Fact]
    public void Evaluate_AMultistateLicenseFromAnIssuingHomeState_IsCoveredByMultistate()
    {
        // Arrange
        var held = new[] { Held(_texas) };
        var compacts = new[] { NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida)) };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.CoveredByMultistate, result.Path);
        Assert.Equal("NLC", result.Compact!.Code);
        Assert.Contains(result.Reasons, x => x.Contains("NLC"));
        Assert.False(result.PossibleIfHomeStateIsMember);
    }

    [Fact]
    public void Evaluate_APrivilegeCompactBetweenIssuingMembers_IsCompactPrivilege_AndCarriesTheLimits()
    {
        // Arrange
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("PSYPACT", CompactKindConstants.PracticePrivilege,
                Member(_texas), Member(_florida, notes: "Telehealth only")),
        };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.CompactPrivilege, result.Path);
        Assert.Equal("Telehealth only", result.TargetMember!.Notes);
    }

    [Fact]
    public void Evaluate_AnExpeditedCompactBetweenIssuingMembers_IsCompactExpedited()
    {
        // Arrange
        var held = new[] { Held(_texas) };
        var requirement = NewRequirement(_florida, fee: 400m);
        var compacts = new[] { NewCompact("IMLC", CompactKindConstants.ExpeditedLicense, Member(_texas), Member(_florida)) };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, compacts, [requirement]);

        // Assert
        Assert.Equal(LicensePathConstants.CompactExpedited, result.Path);
        Assert.Equal("IMLC", result.Compact!.Code);
        Assert.Equal(400m, result.Requirement!.ApplicationFeeUsd);
    }

    [Fact]
    public void Evaluate_WithNoRouteIn_IsStandardApplication_AndCarriesTheRequirement()
    {
        // Arrange
        var requirement = NewRequirement(_florida, fee: 250m, daysLow: 30, daysHigh: 60);

        // Act
        var result = ResultFor(_florida, [], null, [], [requirement]);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
        Assert.Same(requirement, result.Requirement);
        Assert.Null(result.Compact);
    }

    [Fact]
    public void Evaluate_ALocationThatIssuesNoLicenses_IsNotAvailable()
    {
        // Arrange
        var territory = NewState("AA", "Armed Forces Americas", isLicensedLocation: false);

        // Act
        var result = ResultFor(territory, [Held(territory)], territory.Id, [], [], extraStates: [territory]);

        // Assert
        Assert.Equal(LicensePathConstants.NotAvailable, result.Path);
        Assert.Null(result.Requirement);
        Assert.Null(result.AsOfDate);
    }

    // -------------------------------------------------------------------- what is not "already licensed"

    [Fact]
    public void Evaluate_AnExpiredLicense_IsNotAlreadyLicensed()
    {
        var held = new[] { Held(_texas, expires: Now.AddDays(-1)) };

        var result = ResultFor(_texas, held, null, [], []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Fact]
    public void Evaluate_ALicenseExpiringRightNow_IsNotAlreadyLicensed()
    {
        var held = new[] { Held(_texas, expires: Now) };

        var result = ResultFor(_texas, held, null, [], []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Fact]
    public void Evaluate_AnInactiveLicense_IsNotAlreadyLicensed()
    {
        var held = new[] { Held(_texas, isActive: false) };

        var result = ResultFor(_texas, held, null, [], []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Fact]
    public void Evaluate_ALicenseForADifferentDiscipline_IsNotAlreadyLicensed()
    {
        var held = new[] { new PlannerHeldLicense(_texas.Id, Guid.NewGuid(), true, null) };

        var result = ResultFor(_texas, held, null, [], []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Fact]
    public void Evaluate_ALicenseWithNoDiscipline_IsNotAlreadyLicensed()
    {
        var held = new[] { new PlannerHeldLicense(_texas.Id, null, true, null) };

        var result = ResultFor(_texas, held, null, [], []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Fact]
    public void Evaluate_AnExpiredHomeLicense_OpensNoCompactRoute()
    {
        // Arrange
        var held = new[] { Held(_texas, expires: Now.AddDays(-30)) };
        var compacts = new[] { NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida)) };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    // ------------------------------------------------------------------------ only Issuing counts

    [Theory]
    [InlineData(CompactMemberStatusConstants.Enacted)]
    [InlineData(CompactMemberStatusConstants.Implementing)]
    [InlineData(CompactMemberStatusConstants.Withdrawn)]
    public void Evaluate_ATargetThatIsNotIssuing_IsNeverOfferedAsAMultistateRoute(CompactMemberStatusConstants status)
    {
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida, status)),
        };

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Theory]
    [InlineData(CompactMemberStatusConstants.Enacted)]
    [InlineData(CompactMemberStatusConstants.Implementing)]
    [InlineData(CompactMemberStatusConstants.Withdrawn)]
    public void Evaluate_ATargetThatIsNotIssuing_IsNeverOfferedAsAPrivilegeRoute(CompactMemberStatusConstants status)
    {
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("PT", CompactKindConstants.PracticePrivilege, Member(_texas), Member(_florida, status)),
        };

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Theory]
    [InlineData(CompactMemberStatusConstants.Enacted)]
    [InlineData(CompactMemberStatusConstants.Implementing)]
    [InlineData(CompactMemberStatusConstants.Withdrawn)]
    public void Evaluate_ATargetThatIsNotIssuing_IsNeverOfferedAsAnExpeditedRoute(CompactMemberStatusConstants status)
    {
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("IMLC", CompactKindConstants.ExpeditedLicense, Member(_texas), Member(_florida, status)),
        };

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Theory]
    [InlineData(CompactMemberStatusConstants.Enacted)]
    [InlineData(CompactMemberStatusConstants.Implementing)]
    [InlineData(CompactMemberStatusConstants.Withdrawn)]
    public void Evaluate_AHomeStateThatIsNotIssuing_OpensNoRoute(CompactMemberStatusConstants status)
    {
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas, status), Member(_florida)),
        };

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
    }

    [Fact]
    public void Evaluate_AMultistateLicenseFromANonMemberHomeState_CoversNothing()
    {
        // Arrange: Texas is not in the compact, so a Texas license is just a Texas license.
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_florida), Member(_california)),
        };

        // Act
        var results = Evaluate(held, _texas.Id, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(results, _florida));
        Assert.Equal(LicensePathConstants.StandardApplication, PathFor(results, _california));
        Assert.Equal(LicensePathConstants.AlreadyLicensed, PathFor(results, _texas));
    }

    // --------------------------------------------------------------------------- the home state

    [Fact]
    public void Evaluate_WithAHomeStateButNoLicenseThere_OffersNoCompactRoute()
    {
        // Arrange: lives in Texas, holds only a California license.
        var held = new[] { Held(_california) };
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida), Member(_california)),
        };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
        Assert.False(result.PossibleIfHomeStateIsMember);
    }

    [Fact]
    public void Evaluate_WithNoHomeState_OffersNoCompactRoute_ButSaysOneMightExist()
    {
        // Arrange
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida)),
        };

        // Act
        var result = ResultFor(_florida, held, null, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
        Assert.True(result.PossibleIfHomeStateIsMember);
    }

    [Fact]
    public void Evaluate_WithNoHomeState_PossibleIsFalseWhenNoIssuingCompactReachesTheTarget()
    {
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense,
                Member(_texas), Member(_florida, CompactMemberStatusConstants.Enacted)),
        };

        var result = ResultFor(_florida, [], null, compacts, []);

        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
        Assert.False(result.PossibleIfHomeStateIsMember);
    }

    [Fact]
    public void Evaluate_APossibleRoute_IsNotAClaim_SoItIsNeverACompactPath()
    {
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida)),
        };

        var results = Evaluate([], null, compacts, []);

        Assert.DoesNotContain(results, x => x.Path is LicensePathConstants.CoveredByMultistate
            or LicensePathConstants.CompactPrivilege or LicensePathConstants.CompactExpedited);
    }

    [Fact]
    public void Evaluate_TheHomeStateItself_IsAlreadyLicensed_NotACompactRoute()
    {
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida)),
        };

        var result = ResultFor(_texas, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.AlreadyLicensed, result.Path);
        Assert.Null(result.Compact);
    }

    // ----------------------------------------------------------------- kinds are never conflated

    [Fact]
    public void Evaluate_AnExpeditedCompact_IsNeverReportedAsCoveredByMultistate()
    {
        // Arrange: the IMLC makes a faster route to a separate license, it does not make you licensed.
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("IMLC", CompactKindConstants.ExpeditedLicense, Member(_texas), Member(_florida), Member(_california)),
        };

        // Act
        var results = Evaluate(held, _texas.Id, compacts, []);

        // Assert
        Assert.DoesNotContain(results, x => x.Path == LicensePathConstants.CoveredByMultistate);
        Assert.DoesNotContain(results, x => x.Path == LicensePathConstants.CompactPrivilege);
        Assert.Equal(LicensePathConstants.CompactExpedited, PathFor(results, _florida));
        Assert.Equal(LicensePathConstants.CompactExpedited, PathFor(results, _california));
    }

    // ------------------------------------------------------------------------- preference order

    [Fact]
    public void Evaluate_WhenSeveralRoutesApply_AMultistateLicenseWins()
    {
        var held = new[] { Held(_texas) };
        var compacts = AllThreeKinds();

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.CoveredByMultistate, result.Path);
    }

    [Fact]
    public void Evaluate_WithoutAMultistateRoute_APrivilegeBeatsAnExpeditedLicense()
    {
        var held = new[] { Held(_texas) };
        var compacts = AllThreeKinds().Where(x => x.Kind != CompactKindConstants.MultistateLicense).ToArray();

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.CompactPrivilege, result.Path);
    }

    [Fact]
    public void Evaluate_WithOnlyAnExpeditedRoute_ItIsOffered()
    {
        var held = new[] { Held(_texas) };
        var compacts = AllThreeKinds().Where(x => x.Kind == CompactKindConstants.ExpeditedLicense).ToArray();

        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        Assert.Equal(LicensePathConstants.CompactExpedited, result.Path);
    }

    [Fact]
    public void Evaluate_ALicenseInTheTargetStateBeatsEveryCompactRoute()
    {
        var held = new[] { Held(_texas), Held(_florida) };

        var result = ResultFor(_florida, held, _texas.Id, AllThreeKinds(), []);

        Assert.Equal(LicensePathConstants.AlreadyLicensed, result.Path);
    }

    [Fact]
    public void Evaluate_AnIssuingCompactBeatsANonIssuingOneOfTheSameKind()
    {
        // Arrange: the first compact by code only enacted Florida, the second issues.
        var held = new[] { Held(_texas) };
        var compacts = new[]
        {
            NewCompact("AAA", CompactKindConstants.MultistateLicense,
                Member(_texas), Member(_florida, CompactMemberStatusConstants.Enacted)),
            NewCompact("BBB", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida)),
        };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, compacts, []);

        // Assert
        Assert.Equal(LicensePathConstants.CoveredByMultistate, result.Path);
        Assert.Equal("BBB", result.Compact!.Code);
    }

    // ------------------------------------------------------------------------ the requirement row

    [Fact]
    public void Evaluate_AMissingRequirementRow_IsStandardApplicationWithNoRequirement_NeverZero()
    {
        // Act
        var result = ResultFor(_florida, [], null, [], []);

        // Assert
        Assert.Equal(LicensePathConstants.StandardApplication, result.Path);
        Assert.Null(result.Requirement);
        Assert.Null(result.AsOfDate);
    }

    [Fact]
    public void Evaluate_ARequirementWithBlankFeeAndTime_KeepsThemNull()
    {
        // Arrange
        var requirement = NewRequirement(_florida);

        // Act
        var result = ResultFor(_florida, [], null, [], [requirement]);

        // Assert
        Assert.Null(result.Requirement!.ApplicationFeeUsd);
        Assert.Null(result.Requirement.DaysLow);
        Assert.Null(result.Requirement.DaysHigh);
    }

    [Fact]
    public void Evaluate_ARequirementForAnotherState_IsNotAttached()
    {
        var requirements = new[] { NewRequirement(_california, fee: 100m) };

        var result = ResultFor(_florida, [], null, [], requirements);

        Assert.Null(result.Requirement);
    }

    // ----------------------------------------------------------------------------- shape and AsOf

    [Fact]
    public void Evaluate_ReturnsOneResultPerState_OrderedByStateName()
    {
        // Arrange: handed over in a different order from the one we expect back.
        var states = new[] { _texas, _california, _florida };

        // Act
        var results = LicensePlannerEngine.Evaluate(_discipline, [], null, states, [], [], Now);

        // Assert
        Assert.Equal(new[] { "California", "Florida", "Texas" }, results.Select(x => x.State.Name));
    }

    [Fact]
    public void Evaluate_ACompactRoute_ReportsTheOldestAsOfDateOfTheRowsItUsed()
    {
        // Arrange: compact checked in September, home member in June, target member in March.
        var oldest = new DateTime(2026, 3, 1, 0, 0, 0, DateTimeKind.Utc);
        var held = new[] { Held(_texas) };
        var compact = NewCompact("NLC", CompactKindConstants.MultistateLicense,
            Member(_texas) with { AsOfDate = new DateTime(2026, 6, 1, 0, 0, 0, DateTimeKind.Utc) },
            Member(_florida) with { AsOfDate = oldest }) with { AsOfDate = Recent };

        // Act
        var result = ResultFor(_florida, held, _texas.Id, [compact], []);

        // Assert
        Assert.Equal(oldest, result.AsOfDate);
    }

    [Fact]
    public void Evaluate_AStandardApplication_ReportsTheRequirementsAsOfDate()
    {
        var checkedOn = new DateTime(2026, 5, 5, 0, 0, 0, DateTimeKind.Utc);
        var requirement = NewRequirement(_florida) with { AsOfDate = checkedOn };

        var result = ResultFor(_florida, [], null, [], [requirement]);

        Assert.Equal(checkedOn, result.AsOfDate);
    }

    // --------------------------------------------------------------------------------- helpers

    private static PlannerState NewState(string abbr, string name, bool isLicensedLocation = true)
        => new(Guid.NewGuid(), abbr, name, name.ToLowerInvariant().Replace(' ', '-'), isLicensedLocation);

    private PlannerHeldLicense Held(
        PlannerState state, bool isActive = true, DateTime? expires = null)
        => new(state.Id, _discipline, isActive, expires);

    private static PlannerMember Member(
        PlannerState state, CompactMemberStatusConstants status = CompactMemberStatusConstants.Issuing, string? notes = null)
        => new(state.Id, status, notes, "https://example.test/member", Recent);

    private static PlannerCompact NewCompact(string code, CompactKindConstants kind, params PlannerMember[] members)
        => new(code, $"{code} compact", kind, "https://example.test/compact", Recent, members);

    private static PlannerRequirement NewRequirement(
        PlannerState state, decimal? fee = null, int? daysLow = null, int? daysHigh = null)
        => new(state.Id, $"{state.Name} Board", "https://example.test/board", fee, daysLow, daysHigh,
            false, false, false, null, "https://example.test/requirement", Recent);

    /// <summary>NLC, PT and IMLC all issuing in Texas, Florida and California.</summary>
    private PlannerCompact[] AllThreeKinds() =>
    [
        NewCompact("NLC", CompactKindConstants.MultistateLicense, Member(_texas), Member(_florida), Member(_california)),
        NewCompact("PT", CompactKindConstants.PracticePrivilege, Member(_texas), Member(_florida), Member(_california)),
        NewCompact("IMLC", CompactKindConstants.ExpeditedLicense, Member(_texas), Member(_florida), Member(_california)),
    ];

    private IReadOnlyList<PlannerResult> Evaluate(
        IReadOnlyCollection<PlannerHeldLicense> held, Guid? homeStateId,
        IReadOnlyCollection<PlannerCompact> compacts, IReadOnlyCollection<PlannerRequirement> requirements,
        IReadOnlyCollection<PlannerState>? extraStates = null)
    {
        var states = new List<PlannerState> { _texas, _florida, _california };
        if (extraStates is not null) states.AddRange(extraStates);
        return LicensePlannerEngine.Evaluate(_discipline, held, homeStateId, states, compacts, requirements, Now);
    }

    private PlannerResult ResultFor(
        PlannerState state, IReadOnlyCollection<PlannerHeldLicense> held, Guid? homeStateId,
        IReadOnlyCollection<PlannerCompact> compacts, IReadOnlyCollection<PlannerRequirement> requirements,
        IReadOnlyCollection<PlannerState>? extraStates = null)
        => Evaluate(held, homeStateId, compacts, requirements, extraStates).Single(x => x.State.Id == state.Id);

    private static LicensePathConstants PathFor(IReadOnlyList<PlannerResult> results, PlannerState state)
        => results.Single(x => x.State.Id == state.Id).Path;
}
