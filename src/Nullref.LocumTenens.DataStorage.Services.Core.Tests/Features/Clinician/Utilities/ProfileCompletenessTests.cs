using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Clinician.Utilities;

/// <summary>
/// The profile-completeness meter. It is computed, never stored, and it returns what is missing
/// ranked by how much it is worth rather than a bare number.
/// </summary>
public class ProfileCompletenessTests : TestBase
{
    public ProfileCompletenessTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
    }

    /// <summary>The weights are a product decision; this pins the total so a change is deliberate.</summary>
    [Fact]
    public void TheChecksAddUpToOneHundred()
    {
        Assert.Equal(100, ProfileCompleteness.TotalWeight);
        Assert.Equal(12, ProfileCompleteness.CheckCount);
    }

    [Fact]
    public void Evaluate_AnEmptyProfile_ScoresZero_AndListsEveryGap_HeaviestFirst()
    {
        var result = ProfileCompleteness.Evaluate(new DbEntity.Clinician(), new ProfileCredentialCounts(0, 0, 0));

        Assert.Equal(0, result.Percent);
        Assert.Equal(0, result.CompletedCount);
        Assert.Equal(12, result.Gaps.Count);
        Assert.Equal("Verified state license", result.Gaps[0].Label);
        Assert.Equal(result.Gaps.Select(x => x.Weight).OrderByDescending(x => x), result.Gaps.Select(x => x.Weight));
    }

    [Fact]
    public void Evaluate_AFullProfile_ScoresOneHundred_WithNoGaps()
    {
        var clinician = new DbEntity.Clinician
        {
            DisciplineId = Guid.NewGuid(),
            SpecialtyId = Guid.NewGuid(),
            Headline = "Board-certified hospitalist",
            YearsExperience = 12,
            ResumeSummary = "Twelve years of inpatient medicine.",
            NpiNumber = "1234567890",
            AvailableFrom = DateTime.UtcNow,
            StateId = Guid.NewGuid(),
            PhoneMobile = "555-0100",
        };

        var result = ProfileCompleteness.Evaluate(clinician, new ProfileCredentialCounts(1, 1, 1));

        Assert.Equal(100, result.Percent);
        Assert.Empty(result.Gaps);
        Assert.Equal(result.TotalCount, result.CompletedCount);
    }

    /// <summary>Zero years is not an answer to "years of experience"; whitespace is not a headline.</summary>
    [Fact]
    public void Evaluate_ZeroYearsAndBlankTextDoNotCount()
    {
        var clinician = new DbEntity.Clinician { YearsExperience = 0, Headline = "   " };

        var result = ProfileCompleteness.Evaluate(clinician, new ProfileCredentialCounts(0, 0, 0));

        Assert.Contains(result.Gaps, x => x.Label == "Years of experience");
        Assert.Contains(result.Gaps, x => x.Label == "Headline");
    }

    /// <summary>
    /// Only a verified, unexpired license, an answered reference and a current resume count — the
    /// same things a facility is shown.
    /// </summary>
    [Fact]
    public async Task LoadCounts_CountsOnlyCredentialsThatMeanSomething()
    {
        var state = context.State.AsNoTracking().First(x => x.IsJobLocation);
        context.ClinicianStateLicense.AddRange(
            License(state, LicenseStatusConstants.Verified, DateTime.UtcNow.AddYears(1)),
            License(state, LicenseStatusConstants.Verified, DateTime.UtcNow.AddDays(-1)),
            License(state, LicenseStatusConstants.Unverified, DateTime.UtcNow.AddYears(1)));
        context.ClinicianReference.AddRange(
            new DbEntity.ClinicianReference { ClinicianId = Clinician.Id, FormattedName = "A", Status = ReferenceStatusConstants.Responded },
            new DbEntity.ClinicianReference { ClinicianId = Clinician.Id, FormattedName = "B", Status = ReferenceStatusConstants.Contacted });
        context.SaveChanges();
        AddClinicianDocument(Clinician.Id, isCurrent: false);
        AddClinicianDocument(Clinician.Id, isCurrent: true);
        AddClinicianDocument(Clinician.Id, documentType: DocumentTypeConstants.StateLicense, fileName: "l.pdf");

        var counts = await ProfileCompleteness.LoadCounts(context, Clinician.Id);

        Assert.Equal(new ProfileCredentialCounts(1, 1, 1), counts);
    }

    private DbEntity.ClinicianStateLicense License(DbEntity.State state, LicenseStatusConstants status, DateTime expires) => new()
    {
        ClinicianId = Clinician.Id,
        StateId = state.Id,
        StateName = state.Name,
        LicenseNumber = Guid.NewGuid().ToString("N")[..8],
        ExpireDate = expires,
        Status = status,
    };
}
