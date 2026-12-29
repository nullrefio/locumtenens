namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Utilities;

public class ApplicationExtensionsTests : HirehubTestBase
{
    private static readonly DateTime s_now = new(2026, 9, 30, 12, 0, 0, DateTimeKind.Utc);

    private static DbEntity.ClinicianStateLicense License(
        DbEntity.State? state,
        LicenseStatusConstants status = LicenseStatusConstants.Verified,
        DateTime? expires = null,
        bool compact = false,
        bool active = true,
        bool training = false,
        string? typedName = null)
        => new()
        {
            State = state,
            StateId = state?.Id,
            StateName = typedName ?? state?.Name ?? "Unknown",
            Status = status,
            ExpireDate = expires,
            IsCompact = compact,
            IsActive = active,
            IsTraining = training,
        };

    private List<DbEntity.State> States() => context.State.AsNoTracking().OrderBy(x => x.Abbr).ToList();

    [Fact]
    public void ToHirehubModel_ReferencesTheClinicianAndJobByTheirPushedIds_AndKeepsTheFacilityNotePrivate()
    {
        // Arrange
        var added = AddApplication();
        var application = context.JobApplication.AsNoTracking().WithHirehubIncludes().First(x => x.Id == added.Id);
        application.FacilityNote = "private note";

        // Act
        var model = application.ToHirehubModel([], s_now);

        // Assert
        Assert.Equal(HirehubExternalId.For(application.ClinicianId), model.CandidateExternalId);
        Assert.Equal(HirehubExternalId.For(application.JobId), model.JobExternalId);
        Assert.Equal("I would love this assignment.", model.CoverLetter);
        Assert.Equal("Mobile", model.Source);
        Assert.Null(model.Candidate);
        Assert.Null(model.PostingId);
        Assert.Equal(TimeSpan.Zero, model.AppliedAt!.Value.Offset);
        Assert.DoesNotContain(model.SupplementalAnswers, x => x.Answer.Contains("private note"));
    }

    [Fact]
    public void ToHirehubModel_TheLicensesHandedInAppearAsLicensedStates()
    {
        // Arrange
        var added = AddApplication();
        var application = context.JobApplication.AsNoTracking().WithHirehubIncludes().First(x => x.Id == added.Id);
        var state = States()[0];
        // The self-reported list is only the fallback for a profile with no license rows.
        application.Clinician.LicensedStateAbbrs = [];

        // Act
        var withLicense = application.ToHirehubModel([License(state)], s_now);
        var without = application.ToHirehubModel([], s_now);

        // Assert
        Assert.Equal(state.Abbr, Assert.Single(withLicense.SupplementalAnswers, x => x.Question == "Licensed states").Answer);
        Assert.DoesNotContain(without.SupplementalAnswers, x => x.Question == "Licensed states");
    }

    [Fact]
    public void WithHirehubIncludes_LoadsTheJobAndClinicianLookupsTheMapperReads()
    {
        // Arrange
        var added = AddApplication();

        // Act
        var application = context.JobApplication.AsNoTracking().WithHirehubIncludes().First(x => x.Id == added.Id);

        // Assert
        Assert.True(application.Job.IsLoadedForHirehub());
        Assert.NotNull(application.Clinician.State);
        Assert.NotNull(application.Clinician.Discipline);
        Assert.NotNull(application.Clinician.Specialty);
    }

    [Theory]
    [InlineData(ApplicationSourceConstants.Website, "Website")]
    [InlineData(ApplicationSourceConstants.Mobile, "Mobile")]
    [InlineData(ApplicationSourceConstants.Referral, "Referral")]
    [InlineData(ApplicationSourceConstants.Recruiter, "Recruiter")]
    [InlineData(ApplicationSourceConstants.JobAlert, "Job alert")]
    public void ToHirehubSource_LabelsEveryChannel(ApplicationSourceConstants source, string expected)
        => Assert.Equal(expected, source.ToHirehubSource());

    [Fact]
    public void ToHirehubSupplementalAnswers_CarriesTheClinicianProfile_AndSkipsWhatIsBlank()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.Headline = "Locum anesthesiologist, 8 years";
        clinician.YearsExperience = 8;
        clinician.NpiNumber = "1234567890";
        clinician.IsBoardCertified = true;
        clinician.City = "Austin";
        clinician.AvailableFrom = new DateTime(2026, 11, 1);
        clinician.LinkedInUrl = null;
        clinician.LicensedStateAbbrs = [];

        // Act
        var answers = clinician.ToHirehubSupplementalAnswers([], s_now).ToDictionary(x => x.Question, x => x.Answer);

        // Assert
        Assert.Equal("Locum anesthesiologist, 8 years", answers["Headline"]);
        Assert.Equal(clinician.Discipline!.Name, answers["Discipline"]);
        Assert.Equal(clinician.Specialty!.Name, answers["Specialty"]);
        Assert.Equal("8", answers["Years of experience"]);
        Assert.Equal("1234567890", answers["NPI number"]);
        Assert.Equal("Board certified", answers["Board status"]);
        Assert.Equal($"Austin, {clinician.State!.Abbr}", answers["Location"]);
        Assert.Equal("2026-11-01", answers["Available from"]);
        Assert.DoesNotContain("LinkedIn", answers.Keys);
        Assert.DoesNotContain("Licensed states", answers.Keys);
    }

    [Fact]
    public void ToHirehubSupplementalAnswers_WithNoLicenseRows_FallsBackToTheSelfReportedStates()
    {
        // Arrange
        var clinician = context.Clinician.AsNoTracking().WithHirehubIncludes().First();
        clinician.LicensedStateAbbrs = ["tx", " AZ ", "TX", ""];

        // Act
        var answers = clinician.ToHirehubSupplementalAnswers([], s_now).ToDictionary(x => x.Question, x => x.Answer);

        // Assert
        Assert.Equal("AZ, TX", answers["Licensed states"]);
    }

    [Fact]
    public void ToHirehubSupplementalAnswers_LicenseRowsWinOverTheSelfReportedStates()
    {
        // Arrange
        var clinician = context.Clinician.AsNoTracking().WithHirehubIncludes().First();
        clinician.LicensedStateAbbrs = ["TX", "AZ"];
        var state = States()[0];

        // Act
        var answers = clinician.ToHirehubSupplementalAnswers([License(state)], s_now).ToDictionary(x => x.Question, x => x.Answer);

        // Assert
        Assert.Equal(state.Abbr, answers["Licensed states"]);
    }

    [Fact]
    public void ToHirehubSupplementalAnswers_NeverSendsIdentifiersOrImmigrationDetails()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.DeaNumber = "AB1234567";
        clinician.MedicaidNumber = "MCD-99887";
        clinician.FcvsReference = "FCVS-55443";
        clinician.VisaType = "H-1B";
        clinician.HasGreenCard = true;

        // Act
        var answers = clinician.ToHirehubSupplementalAnswers([], s_now);

        // Assert
        var everything = string.Join('|', answers.Select(x => $"{x.Question}={x.Answer}"));
        Assert.DoesNotContain("AB1234567", everything);
        Assert.DoesNotContain("MCD-99887", everything);
        Assert.DoesNotContain("FCVS-55443", everything);
        Assert.DoesNotContain("H-1B", everything);
        Assert.DoesNotContain(answers, x => x.Question.Contains("DEA") || x.Question.Contains("Medicaid") || x.Question.Contains("FCVS") || x.Question.Contains("Visa") || x.Question.Contains("Green"));
    }

    [Theory]
    [InlineData(true, true, "Board certified")]
    [InlineData(true, false, "Board certified")]
    [InlineData(false, true, "Board eligible")]
    [InlineData(false, false, null)]
    public void ToBoardStatus_CertifiedBeatsEligible_AndNeitherSaysNothing(bool certified, bool eligible, string? expected)
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.IsBoardCertified = certified;
        clinician.IsBoardEligible = eligible;

        // Act
        var status = clinician.ToBoardStatus();
        var answers = clinician.ToHirehubSupplementalAnswers([], s_now);

        // Assert
        Assert.Equal(expected, status);
        Assert.Equal(expected is null, !answers.Any(x => x.Question == "Board status"));
    }

    [Fact]
    public void ToHirehubSupplementalAnswers_ASparseProfile_SendsOnlyWhatIsThere()
    {
        // Arrange
        var clinician = LoadClinician();
        clinician.Headline = null;
        clinician.Discipline = null;
        clinician.Specialty = null;
        clinician.YearsExperience = null;
        clinician.NpiNumber = null;
        clinician.IsBoardCertified = false;
        clinician.IsBoardEligible = false;
        clinician.City = null;
        clinician.State = null;
        clinician.AvailableFrom = null;
        clinician.LinkedInUrl = null;
        clinician.LicensedStateAbbrs = [];

        // Act / Assert
        Assert.Empty(clinician.ToHirehubSupplementalAnswers([], s_now));
    }

    [Fact]
    public void ToLicensedStates_ListsCurrentLicensesOnly_AndFlagsACompactOne()
    {
        // Arrange
        var state = States();
        var licenses = new[]
        {
            License(state[0], LicenseStatusConstants.Verified, compact: true),
            License(state[1], LicenseStatusConstants.Unverified, expires: s_now.AddDays(30)),
            License(state[2], LicenseStatusConstants.Expired),
            License(state[3], LicenseStatusConstants.Verified, expires: s_now.AddDays(-1)),
            License(state[4], LicenseStatusConstants.Rejected),
            License(state[5], LicenseStatusConstants.Verified, active: false),
            License(state[6], LicenseStatusConstants.Verified, training: true),
        };

        // Act
        var licensed = licenses.ToLicensedStates(s_now);

        // Assert
        Assert.Equal($"{state[0].Abbr}, {state[1].Abbr} (compact license held)", licensed);
    }

    [Fact]
    public void ToLicensedStates_ATrainingLicenseIsNeverListed_EvenWhenItIsTheOnlyOne()
    {
        // Arrange
        var licenses = new[] { License(States()[0], training: true, compact: true) };

        // Act / Assert
        Assert.Null(licenses.ToLicensedStates(s_now));
    }

    [Fact]
    public void ToLicensedStates_AnExpiredOrInactiveCompactLicense_DoesNotFlagCompact()
    {
        // Arrange
        var state = States();
        var licenses = new[]
        {
            License(state[0], LicenseStatusConstants.Verified),
            License(state[1], LicenseStatusConstants.Expired, compact: true),
            License(state[2], LicenseStatusConstants.Verified, compact: true, active: false),
        };

        // Act / Assert
        Assert.Equal(state[0].Abbr, licenses.ToLicensedStates(s_now));
    }

    [Fact]
    public void ToLicensedStates_SortsTheStatesAndListsEachOnce()
    {
        // Arrange
        var state = States();
        var licenses = new[]
        {
            License(state[3]),
            License(state[1]),
            License(state[1], LicenseStatusConstants.Unverified),
        };

        // Act / Assert
        Assert.Equal($"{state[1].Abbr}, {state[3].Abbr}", licenses.ToLicensedStates(s_now));
    }

    [Fact]
    public void ToLicensedStates_ALicenseWithNoStateRow_FallsBackToTheStateNameAsTyped()
    {
        // Arrange
        var licenses = new[] { License(null, typedName: "Guam") };

        // Act / Assert
        Assert.Equal("Guam", licenses.ToLicensedStates(s_now));
    }

    [Fact]
    public void ToLicensedStates_NoLicenses_ReturnsNull()
        => Assert.Null(Array.Empty<DbEntity.ClinicianStateLicense>().ToLicensedStates(s_now));

    [Fact]
    public async Task LicensesFor_GroupsTheLicensesByClinician_WithTheirStatesLoaded()
    {
        // Arrange
        var clinicianId = LoadClinician().Id;
        var state = States()[0];
        context.ClinicianStateLicense.Add(new DbEntity.ClinicianStateLicense
        {
            ClinicianId = clinicianId,
            StateId = state.Id,
            StateName = state.Name,
            Status = LicenseStatusConstants.Verified,
        });
        context.SaveChanges();
        context.ChangeTracker.Clear();

        // Act
        var licenses = await context.LicensesFor([clinicianId, clinicianId, Guid.NewGuid()]);

        // Assert
        var found = Assert.Single(licenses[clinicianId]);
        Assert.Equal(state.Abbr, found.State!.Abbr);
        Assert.Empty(licenses[Guid.NewGuid()]);
    }

    [Fact]
    public void ToHirehubSupplementalAnswers_NeverExceedsHirehubsFiftyItems()
    {
        // Act
        var answers = LoadClinician().ToHirehubSupplementalAnswers([], s_now);

        // Assert
        Assert.True(answers.Count <= ApplicationExtensions.MaxSupplementalAnswers);
        Assert.All(answers, x => Assert.True(x.Answer.Length <= ApplicationExtensions.MaxSupplementalAnswer));
    }
}
