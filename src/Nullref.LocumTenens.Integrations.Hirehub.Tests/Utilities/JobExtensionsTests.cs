namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Utilities;

public class JobExtensionsTests : HirehubTestBase
{
    [Fact]
    public void ToHirehubModel_PublishedJob_MapsTheFieldsHirehubHas()
    {
        // Arrange
        var job = LoadJob();
        job.CompValue = 1400;
        job.CompValueMax = 1600;
        job.CompUnit = CompUnitConstants.Week;
        job.DurationWeeks = 13;
        job.Shift = "7a-7p, weekdays";

        // Act
        var model = job.ToHirehubModel(settings)!;

        // Assert
        Assert.Equal(job.Title, model.Title);
        Assert.Equal(job.Facility.Name, model.Facility);
        Assert.Equal(job.JobType.Name, model.EmploymentType);
        Assert.Equal("7a-7p, weekdays", model.Shift);
        Assert.Equal(13, model.DurationWeeks);
        Assert.Equal(DateOnly.FromDateTime(job.StartDate), model.StartDate);
        Assert.Equal(IntegrationJobStatusConstants.Open, model.Status);
        Assert.Contains(job.Discipline.Name, model.Specialty);
        Assert.Contains(job.Specialty.Name, model.Specialty);
        Assert.EndsWith(job.State.Abbr, model.Location);
        Assert.Equal(TimeSpan.Zero, model.SourceUpdatedAt!.Value.Offset);
        Assert.Equal(1400, model.Compensation!.Min);
        Assert.Equal(1600, model.Compensation.Max);
        Assert.Equal("USD", model.Compensation.Currency);
        Assert.Equal(CompensationPeriodConstants.Weekly, model.Compensation.Period);
    }

    [Fact]
    public void ToHirehubModel_Draft_ReturnsNull()
    {
        // Arrange
        var job = LoadJob(status: JobStatusConstants.Draft);

        // Act / Assert
        Assert.Null(job.ToHirehubModel(settings));
    }

    [Theory]
    [InlineData(JobStatusConstants.Published, IntegrationJobStatusConstants.Open)]
    [InlineData(JobStatusConstants.Paused, IntegrationJobStatusConstants.OnHold)]
    [InlineData(JobStatusConstants.Filled, IntegrationJobStatusConstants.Filled)]
    [InlineData(JobStatusConstants.Closed, IntegrationJobStatusConstants.Closed)]
    public void ToHirehubStatus_MapsTheWorkflowStatus(JobStatusConstants status, IntegrationJobStatusConstants expected)
        => Assert.Equal(expected, LoadJob(status: status).ToHirehubStatus());

    [Fact]
    public void ToHirehubStatus_SoftDeletedJob_IsCancelled()
    {
        // Arrange
        var job = LoadJob();
        job.IsDeleted = true;

        // Act / Assert
        Assert.Equal(IntegrationJobStatusConstants.Cancelled, job.ToHirehubStatus());
    }

    [Fact]
    public void ToHirehubStatus_InactiveJob_IsCancelled()
    {
        // Arrange
        var job = LoadJob();
        job.IsActive = false;

        // Act / Assert
        Assert.Equal(IntegrationJobStatusConstants.Cancelled, job.ToHirehubStatus());
    }

    [Theory]
    [InlineData(CompUnitConstants.Hour, CompensationPeriodConstants.Hourly)]
    [InlineData(CompUnitConstants.Day, CompensationPeriodConstants.Daily)]
    [InlineData(CompUnitConstants.Week, CompensationPeriodConstants.Weekly)]
    [InlineData(CompUnitConstants.Year, CompensationPeriodConstants.Annual)]
    public void ToHirehubPeriod_MapsEveryUnit(CompUnitConstants unit, CompensationPeriodConstants expected)
        => Assert.Equal(expected, unit.ToHirehubPeriod());

    [Fact]
    public void ToHirehubCompensation_NoPayRange_IsOmitted()
    {
        // Arrange
        var job = LoadJob();
        job.CompValue = 0;
        job.CompValueMax = null;

        // Act / Assert
        Assert.Null(job.ToHirehubCompensation(settings));
    }

    [Fact]
    public void ToHirehubCompensation_SingleFigure_SendsItAsBothEndsOfTheRange()
    {
        // Arrange
        var job = LoadJob();
        job.CompValue = 1500;
        job.CompValueMax = null;
        job.CompUnit = CompUnitConstants.Day;

        // Act
        var compensation = job.ToHirehubCompensation(settings)!;

        // Assert
        Assert.Equal(1500, compensation.Min);
        Assert.Equal(1500, compensation.Max);
        Assert.Equal(CompensationPeriodConstants.Daily, compensation.Period);
    }

    [Fact]
    public void ToHirehubCompensation_MaxBelowMin_NeverSendsAnInvertedRange()
    {
        // Arrange
        var job = LoadJob();
        job.CompValue = 1500;
        job.CompValueMax = 900;

        // Act
        var compensation = job.ToHirehubCompensation(settings)!;

        // Assert
        Assert.Equal(1500, compensation.Max);
    }

    [Fact]
    public void ToPublicUrl_BuildsTheSitesDetailPath()
    {
        // Arrange
        var job = LoadJob();

        // Act
        var url = job.ToPublicUrl(settings);

        // Assert
        Assert.Equal(
            $"https://www.locumtenens.test/{job.Specialty.Slug}-jobs/{job.Discipline.Slug}/{job.State.Slug}/job-{job.ReferenceId}",
            url);
    }

    [Fact]
    public void ToPublicUrl_NoSiteConfigured_ReturnsNull()
    {
        // Arrange
        settings.SiteBaseUrl = string.Empty;

        // Act / Assert
        Assert.Null(LoadJob().ToPublicUrl(settings));
    }

    [Fact]
    public void ToHirehubModel_PostToCareerSiteOnlyWhenEnabledOpenPaidAndLinked()
    {
        // Arrange
        var job = LoadJob();
        job.CompValue = 1400;
        job.CompValueMax = 1600;

        // Act
        var off = job.ToHirehubModel(settings)!.PostToCareerSite;
        settings.PostJobsToCareerSite = true;
        var on = job.ToHirehubModel(settings)!.PostToCareerSite;
        job.CompValue = 0;
        job.CompValueMax = null;
        var unpaid = job.ToHirehubModel(settings)!.PostToCareerSite;
        job.CompValue = 1400;
        job.Status = JobStatusConstants.Paused;
        var paused = job.ToHirehubModel(settings)!.PostToCareerSite;

        // Assert
        Assert.False(off);
        Assert.True(on);
        Assert.False(unpaid);
        Assert.False(paused);
    }

    [Fact]
    public void ToHirehubDescription_CarriesParagraphsRequirementsAndDetailsHirehubHasNoFieldFor()
    {
        // Arrange
        var job = LoadJob();
        job.Description = ["<p>Join a busy outpatient clinic.</p>", "Great team."];
        job.Requirements = ["State license", "BLS"];
        job.Highlights = ["Free housing", "<b>Malpractice</b> covered"];
        job.Setting = " Outpatient clinic ";
        job.HoursPerWeek = "36";
        job.Call = "1 in 4";
        job.OpenPositions = 2;
        job.EndDate = new DateTime(2026, 12, 31);
        job.IsTelehealth = true;
        job.IsBoardCertificationRequired = true;
        job.IsHot = true;

        // Act
        var description = job.ToHirehubDescription()!;

        // Assert
        Assert.StartsWith("Join a busy outpatient clinic.", description);
        Assert.DoesNotContain("<p>", description);
        Assert.Contains("- State license", description);
        Assert.Contains($"Reference ID: {job.ReferenceId}", description);
        Assert.Contains($"Discipline: {job.Discipline.Name}", description);
        Assert.Contains("Setting: Outpatient clinic", description);
        Assert.Contains("Hours per week: 36", description);
        Assert.Contains("Call: 1 in 4", description);
        Assert.Contains("Open positions: 2", description);
        Assert.Contains("End date: 2026-12-31", description);
        Assert.Contains("Telehealth: Yes", description);
        Assert.Contains("Board certification required: Yes", description);
        Assert.Contains("Urgent: Yes", description);
        Assert.Contains("- Free housing", description);
        Assert.Contains("- Malpractice covered", description);
        Assert.DoesNotContain("<b>", description);
        Assert.True(description.IndexOf("Highlights", StringComparison.Ordinal) < description.IndexOf("Assignment details", StringComparison.Ordinal));
    }

    [Fact]
    public void ToHirehubDescription_LeavesOutTheDetailsTheJobDoesNotHave()
    {
        // Arrange
        var job = LoadJob();
        job.Highlights = null;
        job.Setting = null;
        job.HoursPerWeek = " ";
        job.Call = null;
        job.EndDate = null;
        job.IsTelehealth = false;
        job.IsBoardCertificationRequired = false;
        job.IsHot = false;

        // Act
        var description = job.ToHirehubDescription()!;

        // Assert
        Assert.Contains($"Reference ID: {job.ReferenceId}", description);
        Assert.Contains("Board certification required: No", description);
        Assert.DoesNotContain("Highlights", description);
        Assert.DoesNotContain("Setting:", description);
        Assert.DoesNotContain("Hours per week:", description);
        Assert.DoesNotContain("Call:", description);
        Assert.DoesNotContain("End date:", description);
        Assert.DoesNotContain("Telehealth:", description);
        Assert.DoesNotContain("Urgent:", description);
    }

    [Fact]
    public void ToLocationText_UsesTheCityAndStateAbbreviation_OrTheStateNameWithoutACity()
    {
        // Arrange
        var job = LoadJob();

        // Act
        job.City = " Austin ";
        var withCity = job.ToLocationText();
        job.City = null;
        var withoutCity = job.ToLocationText();

        // Assert
        Assert.Equal($"Austin, {job.State.Abbr}", withCity);
        Assert.Equal(job.State.Name, withoutCity);
    }

    [Fact]
    public void ToHirehubRecruiter_IsTheActiveCreatingSeat_AndNothingElse()
    {
        // Arrange
        var job = LoadJob();
        var seat = new DbEntity.FacilityUser { IsActive = true };

        // Act
        job.CreatedByFacilityUser = seat;
        var active = job.ToHirehubRecruiter();
        seat.IsActive = false;
        var inactive = job.ToHirehubRecruiter();
        job.CreatedByFacilityUser = null;
        var none = job.ToHirehubRecruiter();

        // Assert
        Assert.Equal(HirehubExternalId.For(seat.Id), active);
        Assert.Null(inactive);
        Assert.Null(none);
    }

    [Fact]
    public void ToHirehubModel_LongText_IsClippedToHirehubsLimits()
    {
        // Arrange
        var job = LoadJob();
        job.Summary = new string('s', 400);
        job.City = new string('c', 100);

        // Act
        var model = job.ToHirehubModel(settings)!;

        // Assert
        Assert.True(model.Summary!.Length <= 400);
        Assert.True(model.Location!.Length <= 200);
    }

    [Fact]
    public void IsLoadedForHirehub_JobWithoutItsLookups_IsFalse()
    {
        // Arrange
        var bare = context.Job.AsNoTracking().First();

        // Act / Assert
        Assert.False(bare.IsLoadedForHirehub());
        Assert.True(LoadJob().IsLoadedForHirehub());
    }
}
