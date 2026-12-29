using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Services;
using AnalyticsExtensions = Nullref.LocumTenens.DataStorage.Services.Core.Features.Analytics.Utilities.Extensions;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Analytics.Services;

/// <summary>
/// Hiring analytics, scoped to the caller's facility from the token.
/// </summary>
/// <remarks>
/// These pin the definitions a facility reads the numbers by: a draft was never posted; the funnel
/// always has exactly the five stages and counts only live applications; time-to-fill is
/// PostedDate → FilledDate; and nothing from another facility leaks in.
/// </remarks>
public class HiringAnalyticsServiceTests : TestBase
{
    private readonly HiringAnalyticsService _sut;

    public HiringAnalyticsServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<HiringAnalyticsService>();
    }

    [Fact]
    public async Task Get_CountsTheFixturesPostings_AndItsApplications()
    {
        AddApplication(Clinician.Id, Jobs[0].Id);
        AddApplication(AddClinician().Id, Jobs[0].Id, JobApplicationStatusConstants.Reviewed);
        AddApplication(AddClinician().Id, Jobs[1].Id, JobApplicationStatusConstants.Hired);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Equal(Facility.Id, result.FacilityId);
        Assert.Equal(Jobs.Count, result.JobsPosted);
        Assert.Equal(3, result.TotalApplications);
        Assert.Equal(1, result.TotalHires);
        Assert.Equal(Jobs[0].Id, result.TopJobs.First().JobId);
        Assert.Equal(2, result.TopJobs.First().Applications);
    }

    [Fact]
    public async Task Get_NeverCountsAnotherFacilitysActivity()
    {
        var foreignFacility = AddFacility();
        var foreignJob = AddJob(foreignFacility.Id);
        AddApplication(Clinician.Id, foreignJob.Id);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Equal(0, result.TotalApplications);
        Assert.DoesNotContain(result.TopJobs, x => x.JobId == foreignJob.Id);
    }

    /// <summary>A draft is not a posting yet; it shows in the status breakdown but not in "posted".</summary>
    [Fact]
    public async Task Get_ADraftIsNotCountedAsPosted()
    {
        var draft = AddJob(Facility.Id);
        SetJob(draft.Id, x => x.Status = JobStatusConstants.Draft);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Equal(Jobs.Count, result.JobsPosted);
        Assert.Equal(1, result.JobsByStatus.Single(x => x.Status == JobStatusConstants.Draft).Count);
    }

    [Fact]
    public async Task Get_ADeletedPostingAndItsApplicationsAreLeftOut()
    {
        AddApplication(Clinician.Id, Jobs[0].Id);
        SetJob(Jobs[0].Id, x => x.IsDeleted = true);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Equal(Jobs.Count - 1, result.JobsPosted);
        Assert.Equal(0, result.TotalApplications);
    }

    /// <summary>
    /// The funnel is always the five stages in order, and counts only live applications —
    /// withdrawn and archived rows are exits, not stages.
    /// </summary>
    [Fact]
    public async Task Get_TheFunnelHasTheFiveStages_AndLeavesOutWithdrawnAndArchived()
    {
        AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.Interviewing);
        AddApplication(AddClinician().Id, Jobs[0].Id, JobApplicationStatusConstants.Interviewing, isWithdrawn: true);
        AddApplication(AddClinician().Id, Jobs[0].Id, JobApplicationStatusConstants.Reviewed, isArchived: true);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Equal(Enum.GetValues<JobApplicationStatusConstants>(), result.Funnel.Select(x => x.Status));
        Assert.Equal(1, result.Funnel.Single(x => x.Status == JobApplicationStatusConstants.Interviewing).Count);
        Assert.Equal(0, result.Funnel.Single(x => x.Status == JobApplicationStatusConstants.Reviewed).Count);
        Assert.Equal(1m, result.Funnel.Single(x => x.Status == JobApplicationStatusConstants.Interviewing).Share);
        // The headline total still counts every application received in the window.
        Assert.Equal(3, result.TotalApplications);
    }

    [Fact]
    public async Task Get_TimeToFill_IsPostedDateToFilledDate()
    {
        SetJob(Jobs[0].Id, x =>
        {
            x.PostedDate = DateTime.UtcNow.AddDays(-20);
            x.FilledDate = DateTime.UtcNow.AddDays(-10);
            x.Status = JobStatusConstants.Filled;
        });
        SetJob(Jobs[1].Id, x =>
        {
            x.PostedDate = DateTime.UtcNow.AddDays(-30);
            x.FilledDate = DateTime.UtcNow.AddDays(-10);
            x.Status = JobStatusConstants.Filled;
        });
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Equal(2, result.JobsFilled);
        Assert.Equal(15m, result.MedianTimeToFillDays);
        Assert.Equal(15m, result.MeanTimeToFillDays);
        Assert.Equal(AnalyticsExtensions.Share(2, Jobs.Count), result.FillRate);
    }

    [Fact]
    public async Task Get_WithNothingToMeasure_ReportsNullRatherThanZero()
    {
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel());

        Assert.Null(result.MedianTimeToFillDays);
        Assert.Null(result.MedianTimeToFirstResponseHours);
    }

    [Fact]
    public async Task Get_AJobFilter_NarrowsEverything()
    {
        AddApplication(Clinician.Id, Jobs[0].Id);
        AddApplication(AddClinician().Id, Jobs[1].Id);
        SignInAs(FacilityUser.Id);

        var result = await _sut.Get(new AnalyticsQueryModel { JobFilter = [Jobs[1].Id] });

        Assert.Equal(1, result.JobsPosted);
        Assert.Equal(1, result.TotalApplications);
        Assert.Equal(Jobs[1].Id, Assert.Single(result.TopJobs).JobId);
    }

    /// <summary>The weekly series covers every week of the window, empty weeks included.</summary>
    [Fact]
    public async Task Get_ThePerWeekSeriesIsContinuous_AndStartsOnMondays()
    {
        SignInAs(FacilityUser.Id);
        var to = LocalDate.FromDateTime(DateTime.UtcNow);

        var result = await _sut.Get(new AnalyticsQueryModel { From = to.PlusDays(-27), To = to });

        Assert.InRange(result.PerWeek.Count, 4, 5);
        Assert.All(result.PerWeek, x => Assert.Equal(IsoDayOfWeek.Monday, x.WeekStart.DayOfWeek));
        Assert.All(result.PerWeek.Zip(result.PerWeek.Skip(1)), p => Assert.Equal(7, Period.DaysBetween(p.First.WeekStart, p.Second.WeekStart)));
    }

    [Fact]
    public async Task Get_RefusesAWindowThatEndsBeforeItStarts_OrRunsLongerThanTwoYears()
    {
        SignInAs(FacilityUser.Id);
        var today = LocalDate.FromDateTime(DateTime.UtcNow);

        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Get(new AnalyticsQueryModel { From = today, To = today.PlusDays(-1) }));
        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.Get(new AnalyticsQueryModel { From = today.PlusDays(-(AnalyticsQueryModel.MaxWindowDays + 1)), To = today }));
    }

    [Fact]
    public async Task Get_AClinicianOrAnonymousCaller_IsForbidden()
    {
        SignInAs(Clinician.Id);
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get(new AnalyticsQueryModel()));

        SignOut();
        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Get(new AnalyticsQueryModel()));
    }

    // ------------------------------------------------------------------------- the maths helpers

    [Fact]
    public void Median_OfAnOddAndAnEvenList()
    {
        Assert.Equal(3m, AnalyticsExtensions.Median([5, 1, 3]));
        Assert.Equal(2.5m, AnalyticsExtensions.Median([4, 1, 3, 2]));
        Assert.Null(AnalyticsExtensions.Median([]));
    }

    [Fact]
    public void Share_OfNothing_IsZero_NotAnError()
    {
        Assert.Equal(0m, AnalyticsExtensions.Share(3, 0));
        Assert.Equal(0.3333m, AnalyticsExtensions.Share(1, 3));
    }

    [Theory]
    [InlineData("2026-09-28", "2026-09-28")] // a Monday
    [InlineData("2026-10-04", "2026-09-28")] // the Sunday after
    [InlineData("2026-10-01", "2026-09-28")] // a Thursday
    public void ToWeekStart_IsTheMondayOfThatWeek(string day, string monday)
    {
        Assert.Equal(DateTime.Parse(monday), AnalyticsExtensions.ToWeekStart(DateTime.Parse(day).AddHours(15)));
    }

    private void SetJob(Guid id, Action<DbEntity.Job> change)
    {
        var row = context.Job.AsTracking().Single(x => x.Id == id);
        change(row);
        context.SaveChanges();
        context.ChangeTracker.Clear();
    }
}
