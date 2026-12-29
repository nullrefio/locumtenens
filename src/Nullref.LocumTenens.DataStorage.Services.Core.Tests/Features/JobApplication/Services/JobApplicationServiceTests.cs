using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.JobApplication.Services;

/// <summary>
/// The applicant pipeline and the two dashboards.
/// </summary>
/// <remarks>
/// The pipeline has five stages and only five — New, Reviewed, Interviewing, Offer, Hired.
/// Rejection and withdrawal are not stages: withdrawal is the clinician's own statement about
/// their availability, and archiving is the facility's, and both are orthogonal flags that leave
/// the stage the application actually reached intact. Several tests below exist to keep it that
/// way, because "just one more status" is how the platform this replaces ended up with a dozen.
/// </remarks>
public class JobApplicationServiceTests : TestBase
{
    private readonly JobApplicationService _sut;

    public JobApplicationServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<JobApplicationService>(GetService<MessageService>());
    }

    // ---------------------------------------------------------------------------------- the enum

    /// <summary>
    /// A guard on the requirement itself. If someone adds Rejected or Withdrawn to the enum, this
    /// fails before any UI has been built against it.
    /// </summary>
    [Fact]
    public void Pipeline_HasExactlyFiveStages_InOrder()
    {
        Assert.Equal(
            new[]
            {
                JobApplicationStatusConstants.New,
                JobApplicationStatusConstants.Reviewed,
                JobApplicationStatusConstants.Interviewing,
                JobApplicationStatusConstants.Offer,
                JobApplicationStatusConstants.Hired,
            },
            Enum.GetValues<JobApplicationStatusConstants>());
    }

    // ------------------------------------------------------------------------------------ the list

    [Fact]
    public async Task Get_ReturnsOnlyTheCallersOwnFacilitysApplications()
    {
        SignInAs(FacilityUser.Id);
        AddApplication(Clinician.Id, Jobs[0].Id);

        var foreignFacility = AddFacility();
        var foreignClinician = AddClinician();
        var foreignJob = AddJob(foreignFacility.Id);
        AddApplication(foreignClinician.Id, foreignJob.Id);

        var result = await _sut.Get(new JobApplicationListQueryModel { PageSize = 500 });

        Assert.NotEmpty(result.Items);
        var ownJobIds = Jobs.Select(x => x.Id).ToHashSet();
        Assert.All(result.Items, x => Assert.Contains(x.JobId, ownJobIds));
    }

    [Fact]
    public async Task Get_ExcludesArchivedByDefault()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.UpdateApplicationArchived(application.Id, true);
        context.ChangeTracker.Clear();

        var live = await _sut.Get(new JobApplicationListQueryModel { PageSize = 500 });
        Assert.DoesNotContain(live.Items, x => x.ApplicationId == application.Id);

        var archived = await _sut.Get(new JobApplicationListQueryModel { IsArchived = true, PageSize = 500 });
        Assert.Contains(archived.Items, x => x.ApplicationId == application.Id);
    }

    [Fact]
    public async Task Get_FiltersByStage()
    {
        SignInAs(FacilityUser.Id);
        AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.New);
        var interviewing = AddApplication(AddClinician().Id, Jobs[1].Id, JobApplicationStatusConstants.Interviewing);

        var result = await _sut.Get(new JobApplicationListQueryModel
        {
            StatusFilter = [JobApplicationStatusConstants.Interviewing],
            PageSize = 500,
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(JobApplicationStatusConstants.Interviewing, x.Status));
        Assert.Contains(result.Items, x => x.ApplicationId == interviewing.Id);
    }

    [Fact]
    public async Task Get_FiltersToOnePosting()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        AddApplication(AddClinician().Id, Jobs[1].Id);

        var result = await _sut.Get(new JobApplicationListQueryModel
        {
            JobFilter = application.JobId,
            PageSize = 500,
        });

        Assert.NotEmpty(result.Items);
        Assert.All(result.Items, x => Assert.Equal(application.JobId, x.JobId));
    }

    // ---------------------------------------------------------------------------------- the board

    [Fact]
    public async Task UpdateApplicationStatus_MovesTheStage_AndStampsTheChange()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.New);

        var result = await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Interviewing,
        });

        Assert.Equal(JobApplicationStatusConstants.Interviewing, result.Status);
        context.ChangeTracker.Clear();
        var row = context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id);
        Assert.NotNull(row.StatusChangedTimestamp);
    }

    /// <summary>
    /// Opening an application marks it read. This is what empties the "new applicants" badge, and
    /// it happens on any read of the detail, not only on a stage move.
    /// </summary>
    [Fact]
    public async Task GetApplication_MarksItViewed()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.GetApplication(application.Id);
        context.ChangeTracker.Clear();

        Assert.NotNull(context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).ViewedTimestamp);
    }

    /// <summary>
    /// A null note means "leave the note alone". The board sends one on every card drag, and an
    /// empty string there would quietly wipe whatever the recruiter had typed.
    /// </summary>
    [Fact]
    public async Task UpdateApplicationStatus_WithANullNote_LeavesTheExistingNote()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Reviewed,
            FacilityNote = "Strong candidate, call Tuesday.",
        });
        context.ChangeTracker.Clear();

        await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Interviewing,
            FacilityNote = null,
        });
        context.ChangeTracker.Clear();

        Assert.Equal(
            "Strong candidate, call Tuesday.",
            context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).FacilityNote);
    }

    /// <summary>The counterpart: an empty string is an explicit "clear it".</summary>
    [Fact]
    public async Task UpdateApplicationStatus_WithAnEmptyNote_ClearsIt()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Reviewed,
            FacilityNote = "Typed by mistake.",
        });
        context.ChangeTracker.Clear();

        await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Reviewed,
            FacilityNote = string.Empty,
        });
        context.ChangeTracker.Clear();

        Assert.Null(context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).FacilityNote);
    }

    /// <summary>
    /// Withdrawal is the clinician's statement about their own availability, and the facility does
    /// not get to overrule it by dragging the card back onto the board.
    /// </summary>
    [Fact]
    public async Task UpdateApplicationStatus_IsRefusedOnAWithdrawnApplication()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, isWithdrawn: true);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
            {
                Status = JobApplicationStatusConstants.Hired,
            }));
    }

    /// <summary>
    /// Archiving preserves the stage. "We archived them at Interviewing" is exactly the part worth
    /// knowing when the same person applies again next year.
    /// </summary>
    [Fact]
    public async Task UpdateApplicationArchived_PreservesTheStage()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Interviewing,
        });
        context.ChangeTracker.Clear();

        var result = await _sut.UpdateApplicationArchived(application.Id, true);

        Assert.True(result.IsArchived);
        Assert.Equal(JobApplicationStatusConstants.Interviewing, result.Status);
    }

    [Fact]
    public async Task UpdateApplicationArchived_Unarchives()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.UpdateApplicationArchived(application.Id, true);
        context.ChangeTracker.Clear();
        var result = await _sut.UpdateApplicationArchived(application.Id, false);

        Assert.False(result.IsArchived);
        Assert.Null(context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).ArchivedTimestamp);
    }

    // --------------------------------------------------------------------------------- ownership

    [Fact]
    public async Task GetApplication_IsRefusedForAnotherFacilitysApplication()
    {
        SignInAs(FacilityUser.Id);
        var foreignFacility = AddFacility();
        var foreignJob = AddJob(foreignFacility.Id);
        var foreign = AddApplication(Clinician.Id, foreignJob.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetApplication(foreign.Id));
    }

    // ----------------------------------------------------------------------------------- resume

    /// <summary>
    /// The button on the detail page is gated on this flag rather than just trying the download
    /// and catching a 404, so it should only ever be true when a download will actually succeed.
    /// </summary>
    [Fact]
    public async Task GetApplication_SetsClinicianHasResume_WhenACurrentResumeExists()
    {
        SignInAs(FacilityUser.Id);
        AddClinicianDocument(Clinician.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        var result = await _sut.GetApplication(application.Id);

        Assert.True(result.ClinicianHasResume);
    }

    [Fact]
    public async Task GetApplication_ClinicianHasResumeIsFalse_WhenNoResumeIsOnFile()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        var result = await _sut.GetApplication(application.Id);

        Assert.False(result.ClinicianHasResume);
    }

    /// <summary>
    /// A superseded resume (re-uploaded, so no longer <c>IsCurrent</c>) is kept in storage but is
    /// not what the facility should be offered — the applicant may have fixed exactly what a
    /// recruiter would have flagged.
    /// </summary>
    [Fact]
    public async Task GetApplication_ClinicianHasResumeIsFalse_WhenTheOnlyDocumentIsNotCurrent()
    {
        SignInAs(FacilityUser.Id);
        AddClinicianDocument(Clinician.Id, isCurrent: false);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        var result = await _sut.GetApplication(application.Id);

        Assert.False(result.ClinicianHasResume);
    }

    [Fact]
    public async Task GetApplicationResume_ReturnsTheCliniciansCurrentResumeBytes()
    {
        SignInAs(FacilityUser.Id);
        var bytes = "%PDF-1.4 fake resume"u8.ToArray();
        AddClinicianDocument(Clinician.Id, content: bytes, fileName: "jane-doe-cv.pdf", contentType: "application/pdf");
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        var result = await _sut.GetApplicationResume(application.Id);

        Assert.Equal(bytes, result.Content);
        Assert.Equal("jane-doe-cv.pdf", result.FileName);
        Assert.Equal("application/pdf", result.ContentType);
    }

    /// <summary>Re-uploading supersedes the old file; the download always follows the newest one.</summary>
    [Fact]
    public async Task GetApplicationResume_ReturnsTheCurrentDocument_NotASupersededOne()
    {
        SignInAs(FacilityUser.Id);
        AddClinicianDocument(Clinician.Id, fileName: "old-resume.pdf", isCurrent: false);
        AddClinicianDocument(Clinician.Id, fileName: "new-resume.pdf", isCurrent: true);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        var result = await _sut.GetApplicationResume(application.Id);

        Assert.Equal("new-resume.pdf", result.FileName);
    }

    [Fact]
    public async Task GetApplicationResume_ThrowsNotFound_WhenTheClinicianHasNoResume()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetApplicationResume(application.Id));
    }

    /// <summary>
    /// The same ownership check every other single-application method has — this is what stops a
    /// facility reading another facility's applicant's CV by guessing an application id.
    /// </summary>
    [Fact]
    public async Task GetApplicationResume_IsRefusedForAnotherFacilitysApplication()
    {
        SignInAs(FacilityUser.Id);
        var foreignFacility = AddFacility();
        var foreignJob = AddJob(foreignFacility.Id);
        AddClinicianDocument(Clinician.Id);
        var foreign = AddApplication(Clinician.Id, foreignJob.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetApplicationResume(foreign.Id));
    }

    [Fact]
    public async Task UpdateApplicationStatus_IsRefusedForAnotherFacilitysApplication()
    {
        SignInAs(FacilityUser.Id);
        var foreignFacility = AddFacility();
        var foreignJob = AddJob(foreignFacility.Id);
        var foreign = AddApplication(Clinician.Id, foreignJob.Id);

        await Assert.ThrowsAsync<ForbiddenException>(
            () => _sut.UpdateApplicationStatus(foreign.Id, new UpdateJobApplicationStatusModel
            {
                Status = JobApplicationStatusConstants.Hired,
            }));
    }

    [Fact]
    public async Task UpdateApplicationStatus_RejectsAStatusOutsideTheEnum()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await Assert.ThrowsAsync<RequestValidationException>(
            () => _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
            {
                Status = (JobApplicationStatusConstants)99,
            }));
    }

    // -------------------------------------------------------------------------------- dashboards

    [Fact]
    public async Task GetFacilityDashboard_CountsAgreeWithTheDatabase()
    {
        SignInAs(FacilityUser.Id);
        AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.New);
        AddApplication(AddClinician().Id, Jobs[1].Id, JobApplicationStatusConstants.Interviewing);
        AddApplication(AddClinician().Id, Jobs[2].Id, isArchived: true);

        var dashboard = await _sut.GetFacilityDashboard();

        Assert.Equal(Facility.Id, dashboard.FacilityId);
        Assert.Equal(
            context.Job.Count(x => x.FacilityId == Facility.Id && x.IsActive && !x.IsDeleted),
            dashboard.ActiveJobCount);
        Assert.Equal(
            context.JobApplication.Include(x => x.Job).Count(x => x.Job.FacilityId == Facility.Id),
            dashboard.TotalApplicationCount);

        // The board only shows live applications, so the five stage counts sum to the live subset
        // rather than to the total — archived and withdrawn rows are in the total but on no column.
        Assert.Equal(
            context.JobApplication
                .Include(x => x.Job)
                .Count(x => x.Job.FacilityId == Facility.Id && !x.IsArchived && !x.IsWithdrawn),
            dashboard.StatusCounts.Sum(x => x.Count));
    }

    /// <summary>
    /// Opening a New application advances it to Reviewed by itself. A recruiter who has read
    /// something has reviewed it, and making them also drag the card is busywork that guarantees
    /// the board drifts out of step with what has actually been looked at.
    /// </summary>
    [Fact]
    public async Task GetApplication_AdvancesNewToReviewed()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.New);

        var result = await _sut.GetApplication(application.Id);

        Assert.Equal(JobApplicationStatusConstants.Reviewed, result.Status);
    }

    /// <summary>
    /// …but only from New. Re-opening an application that has reached Offer must not knock it back
    /// down the pipeline.
    /// </summary>
    [Fact]
    public async Task GetApplication_DoesNotRewindALaterStage()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await _sut.UpdateApplicationStatus(application.Id, new UpdateJobApplicationStatusModel
        {
            Status = JobApplicationStatusConstants.Offer,
        });
        context.ChangeTracker.Clear();

        var result = await _sut.GetApplication(application.Id);

        Assert.Equal(JobApplicationStatusConstants.Offer, result.Status);
    }

    /// <summary>
    /// Every stage appears even at zero, so the board's five columns never reflow as applications
    /// move through them.
    /// </summary>
    [Fact]
    public async Task GetFacilityDashboard_ReportsAllFiveStages()
    {
        SignInAs(FacilityUser.Id);
        AddApplication(Clinician.Id, Jobs[0].Id);

        var dashboard = await _sut.GetFacilityDashboard();

        Assert.Equal(5, dashboard.StatusCounts.Count);
        Assert.Equal(
            Enum.GetValues<JobApplicationStatusConstants>(),
            dashboard.StatusCounts.Select(x => x.Status));
    }

    [Fact]
    public async Task GetClinicianDashboard_CountsAgreeWithTheDatabase()
    {
        SignInAs(Clinician.Id);
        AddApplication(Clinician.Id, Jobs[0].Id);
        AddApplication(Clinician.Id, Jobs[1].Id);
        AddSavedJob(Clinician.Id, Jobs[2].Id);

        var dashboard = await _sut.GetClinicianDashboard();

        Assert.Equal(
            context.JobApplication.Count(x => x.ClinicianId == Clinician.Id),
            dashboard.TotalApplications);
        Assert.Equal(
            context.SavedJob.Count(x => x.ClinicianId == Clinician.Id),
            dashboard.SavedJobCount);
        Assert.InRange(dashboard.ProfileCompleteness, 0, 100);
    }

    /// <summary>
    /// The nudge names the fields that are missing rather than showing a bare percentage — the
    /// difference between telling someone off and telling them what to do.
    /// </summary>
    [Fact]
    public async Task GetClinicianDashboard_NamesTheProfileGapsWhenIncomplete()
    {
        SignInAs(Clinician.Id);
        AddApplication(Clinician.Id, Jobs[0].Id);

        var dashboard = await _sut.GetClinicianDashboard();

        if (dashboard.ProfileCompleteness < 100)
            Assert.NotEmpty(dashboard.ProfileGaps);
        else
            Assert.Empty(dashboard.ProfileGaps);
    }

    [Fact]
    public async Task GetClinicianApplications_ReturnsOnlyTheCallersOwn()
    {
        SignInAs(Clinician.Id);
        AddApplication(Clinician.Id, Jobs[0].Id);
        AddApplication(AddClinician().Id, Jobs[1].Id);

        var result = await _sut.GetClinicianApplications();

        Assert.NotEmpty(result.Items);
        Assert.Equal(
            context.JobApplication.Count(x => x.ClinicianId == Clinician.Id),
            result.Items.Count);
    }
}
