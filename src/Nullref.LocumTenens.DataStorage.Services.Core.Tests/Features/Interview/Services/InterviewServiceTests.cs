using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.Interview.Services;

/// <summary>
/// Interview scheduling, both sides of it.
/// </summary>
/// <remarks>
/// The rules under test are the ones <see cref="InterviewService"/>'s remarks spell out: the
/// facility proposes two to five times and only the clinician picks one; proposing moves an
/// application up to Interviewing but never back down from Offer or Hired; nothing is deleted; and
/// the facility side is scoped to the caller's own facility with a Viewer seat read-only.
/// </remarks>
public class InterviewServiceTests : TestBase
{
    private readonly FakeNotificationService _notifications = new();
    private readonly InterviewService _sut;

    public InterviewServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<InterviewService>(_notifications);
    }

    // ------------------------------------------------------------------------------------ propose

    [Fact]
    public async Task Propose_CreatesRoundOne_WithEverySlot_AndNotifiesTheClinician()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, JobApplicationStatusConstants.Reviewed);

        var result = await _sut.Propose(application.Id, NewProposal(3));

        Assert.Equal(1, result.Round);
        Assert.Equal(InterviewStatusConstants.Proposed, result.Status);
        Assert.Equal(3, result.Slots.Count);
        Assert.All(result.Slots, x => Assert.False(x.IsSelected));
        Assert.Null(result.ScheduledStart);

        var notice = Assert.Single(_notifications.ToClinicians);
        Assert.Equal(Clinician.Id, notice.ClinicianId);
        Assert.Equal(NotificationCategoryConstants.InterviewInvite, notice.Message.Category);
        Assert.Equal(result.InterviewId.ToString(), notice.Message.Data["interviewId"]);
    }

    [Theory]
    [InlineData(JobApplicationStatusConstants.New)]
    [InlineData(JobApplicationStatusConstants.Reviewed)]
    public async Task Propose_MovesAnEarlyApplicationUpToInterviewing(JobApplicationStatusConstants from)
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, from);

        await _sut.Propose(application.Id, NewProposal());
        context.ChangeTracker.Clear();

        Assert.Equal(
            JobApplicationStatusConstants.Interviewing,
            context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).Status);
    }

    /// <summary>
    /// A second round for somebody already holding an offer must not drag the pipeline backwards.
    /// </summary>
    [Theory]
    [InlineData(JobApplicationStatusConstants.Offer)]
    [InlineData(JobApplicationStatusConstants.Hired)]
    public async Task Propose_NeverMovesAnApplicationBackwards(JobApplicationStatusConstants from)
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, from);

        await _sut.Propose(application.Id, NewProposal());
        context.ChangeTracker.Clear();

        Assert.Equal(from, context.JobApplication.AsNoTracking().Single(x => x.Id == application.Id).Status);
    }

    [Fact]
    public async Task Propose_NumbersRoundsSequentially()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        var first = await _sut.Propose(application.Id, NewProposal());
        var second = await _sut.Propose(application.Id, NewProposal(startDaysFromNow: 10));

        Assert.Equal(1, first.Round);
        Assert.Equal(2, second.Round);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(6)]
    public async Task Propose_RefusesFewerThanTwoOrMoreThanFiveSlots(int slotCount)
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Propose(application.Id, NewProposal(slotCount)));
        Assert.Empty(context.Interview.AsNoTracking());
    }

    [Fact]
    public async Task Propose_RefusesDuplicateTimes()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var model = NewProposal(2);
        model.Slots[1].ProposedStart = model.Slots[0].ProposedStart;

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Propose(application.Id, model));
    }

    [Fact]
    public async Task Propose_RefusesATimeInThePast()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var model = NewProposal(2);
        model.Slots[0].ProposedStart = LocalDateTime.FromDateTime(DateTime.UtcNow.AddDays(-1));

        await Assert.ThrowsAsync<RequestValidationException>(() => _sut.Propose(application.Id, model));
    }

    [Fact]
    public async Task Propose_RefusesAWithdrawnApplication()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id, isWithdrawn: true);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Propose(application.Id, NewProposal()));
    }

    [Fact]
    public async Task Propose_RefusesAnotherFacilitysApplication()
    {
        var foreignFacility = AddFacility();
        var foreignJob = AddJob(foreignFacility.Id);
        var application = AddApplication(Clinician.Id, foreignJob.Id);
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Propose(application.Id, NewProposal()));
    }

    [Fact]
    public async Task Propose_AnUnknownApplication_IsNotFound()
    {
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Propose(Guid.NewGuid(), NewProposal()));
    }

    [Fact]
    public async Task Propose_RefusesAViewerSeat()
    {
        var viewer = AddSeat(FacilityUserRoleConstants.Viewer);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        SignInAs(viewer.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Propose(application.Id, NewProposal()));
    }

    /// <summary>
    /// Deactivation has to take writes away immediately, whatever the seat's role.
    /// </summary>
    [Fact]
    public async Task Propose_RefusesADeactivatedSeat()
    {
        var recruiter = AddSeat(FacilityUserRoleConstants.Recruiter, isActive: false);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        SignInAs(recruiter.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Propose(application.Id, NewProposal()));
    }

    [Fact]
    public async Task Propose_RefusesAClinicianCaller()
    {
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Propose(application.Id, NewProposal()));
    }

    // ------------------------------------------------------------------------ clinician: select

    [Fact]
    public async Task SelectSlot_ConfirmsTheRound_AtTheChosenTime_AndTellsTheFacility()
    {
        var interview = await ProposedInterview(3);
        var chosen = interview.Slots[1];
        SignInAs(Clinician.Id);

        var result = await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel
        {
            InterviewSlotId = chosen.InterviewSlotId,
            ClinicianNote = "Looking forward to it",
        });

        Assert.Equal(InterviewStatusConstants.Confirmed, result.Status);
        Assert.Equal(chosen.ProposedStart, result.ScheduledStart);
        Assert.False(result.AwaitingResponse);
        Assert.Equal("Looking forward to it", result.ClinicianNote);
        Assert.Single(result.Slots, x => x.IsSelected);
        Assert.True(result.Slots.Single(x => x.IsSelected).InterviewSlotId == chosen.InterviewSlotId);

        var notice = Assert.Single(_notifications.ToFacilityUsers);
        Assert.Equal(FacilityUser.Id, notice.FacilityUserId);
    }

    /// <summary>The slot's own length is what the clinician was shown against that time.</summary>
    [Fact]
    public async Task SelectSlot_TakesTheSlotsOwnDuration()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var model = NewProposal(2);
        model.DurationMinutes = 30;
        model.Slots[1].DurationMinutes = 90;
        var interview = await _sut.Propose(application.Id, model);
        var ninety = interview.Slots.Single(x => x.DurationMinutes == 90);

        SignInAs(Clinician.Id);
        var result = await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = ninety.InterviewSlotId });

        Assert.Equal(90, result.DurationMinutes);
    }

    [Fact]
    public async Task SelectSlot_ASlotFromAnotherRound_IsNotFound()
    {
        var interview = await ProposedInterview();
        var other = await ProposedInterview(applicationClinician: AddClinician());
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.SelectSlot(
            interview.InterviewId,
            new SelectInterviewSlotModel { InterviewSlotId = other.Slots[0].InterviewSlotId }));
    }

    /// <summary>Slot selection is the application's own clinician's alone.</summary>
    [Fact]
    public async Task SelectSlot_RefusesSomebodyElsesInterview()
    {
        var interview = await ProposedInterview();
        var stranger = AddClinician();
        SignInAs(stranger.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.SelectSlot(
            interview.InterviewId,
            new SelectInterviewSlotModel { InterviewSlotId = interview.Slots[0].InterviewSlotId }));
    }

    [Fact]
    public async Task SelectSlot_RefusesARoundThatIsAlreadyConfirmed()
    {
        var interview = await ProposedInterview();
        SignInAs(Clinician.Id);
        await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = interview.Slots[0].InterviewSlotId });

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.SelectSlot(
            interview.InterviewId,
            new SelectInterviewSlotModel { InterviewSlotId = interview.Slots[1].InterviewSlotId }));
    }

    // ----------------------------------------------------------------------- clinician: decline

    [Fact]
    public async Task Decline_KeepsTheRound_WithItsSlots_AndClearsTheSelection()
    {
        var interview = await ProposedInterview();
        SignInAs(Clinician.Id);
        await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = interview.Slots[0].InterviewSlotId });

        var result = await _sut.Decline(interview.InterviewId, new DeclineInterviewModel { ClinicianNote = "Took another post" });
        context.ChangeTracker.Clear();

        Assert.Equal(InterviewStatusConstants.Declined, result.Status);
        Assert.Null(result.ScheduledStart);
        Assert.Equal("Took another post", result.ClinicianNote);
        Assert.All(result.Slots, x => Assert.False(x.IsSelected));
        Assert.Equal(2, context.InterviewSlot.AsNoTracking().Count(x => x.InterviewId == interview.InterviewId));
    }

    [Fact]
    public async Task Decline_RefusesAFinishedRound()
    {
        var interview = await ProposedInterview();
        SignInAs(FacilityUser.Id);
        await _sut.Cancel(interview.InterviewId, new InterviewOutcomeModel());
        SignInAs(Clinician.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Decline(interview.InterviewId, new DeclineInterviewModel()));
    }

    // ---------------------------------------------------------------------- facility: reschedule

    /// <summary>
    /// A reschedule is a fresh offer of times, not a rewrite of what the clinician was shown: the
    /// old slots stay, deselected, and the round goes back to waiting on the clinician.
    /// </summary>
    [Fact]
    public async Task Reschedule_KeepsTheOldSlots_AddsTheNewOnes_AndReopensTheRound()
    {
        var interview = await ProposedInterview(2);
        SignInAs(Clinician.Id);
        await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = interview.Slots[0].InterviewSlotId });
        _notifications.ToClinicians.Clear();

        SignInAs(FacilityUser.Id);
        var result = await _sut.Reschedule(interview.InterviewId, new RescheduleInterviewModel
        {
            Slots = NewSlots(3, startDaysFromNow: 20),
            Location = "Building B",
        });

        Assert.Equal(InterviewStatusConstants.Rescheduled, result.Status);
        Assert.Null(result.ScheduledStart);
        Assert.Equal(5, result.Slots.Count);
        Assert.All(result.Slots, x => Assert.False(x.IsSelected));
        Assert.Equal("Building B", result.Location);
        Assert.Single(_notifications.ToClinicians);
    }

    [Fact]
    public async Task Reschedule_AnEmptyStringClearsAField_ANullLeavesItAlone()
    {
        SignInAs(FacilityUser.Id);
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        var proposal = NewProposal();
        proposal.Location = "Main campus";
        proposal.FacilityNote = "Bring your license";
        var interview = await _sut.Propose(application.Id, proposal);

        var result = await _sut.Reschedule(interview.InterviewId, new RescheduleInterviewModel
        {
            Slots = NewSlots(2, startDaysFromNow: 20),
            Location = "",
            FacilityNote = null,
        });

        Assert.Null(result.Location);
        Assert.Equal("Bring your license", result.FacilityNote);
    }

    /// <summary>After a reschedule the clinician can pick again — Rescheduled is awaiting them.</summary>
    [Fact]
    public async Task Reschedule_LetsTheClinicianPickAgain()
    {
        var interview = await ProposedInterview();
        SignInAs(FacilityUser.Id);
        var rescheduled = await _sut.Reschedule(interview.InterviewId, new RescheduleInterviewModel { Slots = NewSlots(2, startDaysFromNow: 20) });
        var newest = rescheduled.Slots.OrderByDescending(x => x.ProposedStart).First();

        SignInAs(Clinician.Id);
        var result = await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = newest.InterviewSlotId });

        Assert.Equal(InterviewStatusConstants.Confirmed, result.Status);
        Assert.Equal(newest.ProposedStart, result.ScheduledStart);
    }

    [Fact]
    public async Task Reschedule_RefusesAClosedRound()
    {
        var interview = await ProposedInterview();
        SignInAs(FacilityUser.Id);
        await _sut.Complete(interview.InterviewId, new InterviewOutcomeModel());

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Reschedule(
            interview.InterviewId,
            new RescheduleInterviewModel { Slots = NewSlots(2, startDaysFromNow: 20) }));
    }

    // ------------------------------------------------------------------------ facility: outcomes

    [Fact]
    public async Task Cancel_Complete_ApplyToAnOpenRound()
    {
        var toCancel = await ProposedInterview();
        var toComplete = await ProposedInterview(applicationClinician: AddClinician());
        SignInAs(FacilityUser.Id);

        var cancelled = await _sut.Cancel(toCancel.InterviewId, new InterviewOutcomeModel { FacilityNote = "Position filled" });
        var completed = await _sut.Complete(toComplete.InterviewId, new InterviewOutcomeModel());

        Assert.Equal(InterviewStatusConstants.Cancelled, cancelled.Status);
        Assert.Equal("Position filled", cancelled.FacilityNote);
        Assert.Equal(InterviewStatusConstants.Completed, completed.Status);
    }

    /// <summary>There is nothing to fail to attend until the clinician has picked a time.</summary>
    [Fact]
    public async Task MarkNoShow_OnlyAppliesToAConfirmedRound()
    {
        var interview = await ProposedInterview();
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.MarkNoShow(interview.InterviewId, new InterviewOutcomeModel()));

        SignInAs(Clinician.Id);
        await _sut.SelectSlot(interview.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = interview.Slots[0].InterviewSlotId });
        SignInAs(FacilityUser.Id);

        var result = await _sut.MarkNoShow(interview.InterviewId, new InterviewOutcomeModel());
        Assert.Equal(InterviewStatusConstants.NoShow, result.Status);
    }

    [Fact]
    public async Task Cancel_RefusesARoundThatIsAlreadyFinished()
    {
        var interview = await ProposedInterview();
        SignInAs(FacilityUser.Id);
        await _sut.Cancel(interview.InterviewId, new InterviewOutcomeModel());

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Complete(interview.InterviewId, new InterviewOutcomeModel()));
    }

    [Fact]
    public async Task Cancel_RefusesAnotherFacilitysRound()
    {
        var interview = await ProposedInterview();
        var foreignFacility = AddFacility();
        var foreignUser = AddFacilityUser(foreignFacility.Id);
        SignInAs(foreignUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.Cancel(interview.InterviewId, new InterviewOutcomeModel()));
    }

    [Fact]
    public async Task Cancel_AnUnknownRound_IsNotFound()
    {
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.Cancel(Guid.NewGuid(), new InterviewOutcomeModel()));
    }

    // ------------------------------------------------------------------------------------- reads

    /// <summary>Reads are open to every seat, including a Viewer.</summary>
    [Fact]
    public async Task GetForApplication_ReturnsEveryRound_InOrder_ForAViewer()
    {
        var application = AddApplication(Clinician.Id, Jobs[0].Id);
        SignInAs(FacilityUser.Id);
        await _sut.Propose(application.Id, NewProposal());
        await _sut.Propose(application.Id, NewProposal(startDaysFromNow: 10));

        var viewer = AddSeat(FacilityUserRoleConstants.Viewer);
        SignInAs(viewer.Id);
        var result = await _sut.GetForApplication(application.Id);

        Assert.Equal(new[] { 1, 2 }, result.Items.Select(x => x.Round));
    }

    [Fact]
    public async Task GetForApplication_RefusesAnotherFacilitysApplication()
    {
        var foreignFacility = AddFacility();
        var application = AddApplication(Clinician.Id, AddJob(foreignFacility.Id).Id);
        SignInAs(FacilityUser.Id);

        await Assert.ThrowsAsync<ForbiddenException>(() => _sut.GetForApplication(application.Id));
    }

    /// <summary>
    /// An invitation nobody has answered is the one a recruiter most needs to see, so it is listed
    /// (last) rather than dropped; closed rounds and other facilities' rounds are not listed.
    /// </summary>
    [Fact]
    public async Task GetUpcoming_ListsOpenRounds_ConfirmedFirst_AndLeavesOutClosedAndForeignOnes()
    {
        var unanswered = await ProposedInterview();
        var confirmed = await ProposedInterview(applicationClinician: AddClinician());
        var cancelled = await ProposedInterview(applicationClinician: AddClinician());

        var confirmedClinicianId = context.JobApplication.AsNoTracking().Single(x => x.Id == confirmed.ApplicationId).ClinicianId;
        SignInAs(confirmedClinicianId);
        await _sut.SelectSlot(confirmed.InterviewId, new SelectInterviewSlotModel { InterviewSlotId = confirmed.Slots[0].InterviewSlotId });

        SignInAs(FacilityUser.Id);
        await _sut.Cancel(cancelled.InterviewId, new InterviewOutcomeModel());

        var foreignFacility = AddFacility();
        var foreignUser = AddFacilityUser(foreignFacility.Id);
        var foreignApplication = AddApplication(AddClinician().Id, AddJob(foreignFacility.Id).Id);
        SignInAs(foreignUser.Id);
        var foreign = await _sut.Propose(foreignApplication.Id, NewProposal());

        SignInAs(FacilityUser.Id);
        var result = await _sut.GetUpcoming();

        Assert.Equal(new[] { confirmed.InterviewId, unanswered.InterviewId }, result.Items.Select(x => x.InterviewId));
        Assert.DoesNotContain(result.Items, x => x.InterviewId == foreign.InterviewId);
    }

    /// <summary>A clinician never sees another clinician's interviews.</summary>
    [Fact]
    public async Task GetForClinician_ReturnsOnlyTheirOwnRounds()
    {
        var mine = await ProposedInterview();
        await ProposedInterview(applicationClinician: AddClinician());
        SignInAs(Clinician.Id);

        var result = await _sut.GetForClinician();

        var only = Assert.Single(result.Items);
        Assert.Equal(mine.InterviewId, only.InterviewId);
        Assert.True(only.AwaitingResponse);
        Assert.Equal(Facility.Name, only.Facility);
    }

    [Fact]
    public async Task GetForClinician_AnUnknownCaller_IsNotFound()
    {
        SignInAs(Guid.NewGuid());

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetForClinician());
    }

    // ------------------------------------------------------------------------------------ helpers

    private static List<InterviewSlotRequestModel> NewSlots(int count, int startDaysFromNow = 7)
        => Enumerable.Range(0, count)
            .Select(i => new InterviewSlotRequestModel
            {
                // Whole hours, so the round trip through DateTime cannot lose precision.
                ProposedStart = LocalDateTime.FromDateTime(DateTime.UtcNow.Date.AddDays(startDaysFromNow + i).AddHours(14)),
                DurationMinutes = 45,
            })
            .ToList();

    private static ProposeInterviewModel NewProposal(int slotCount = 2, int startDaysFromNow = 7) => new()
    {
        Mode = InterviewModeConstants.Video,
        DurationMinutes = 45,
        MeetingUrl = "https://meet.example.test/abc",
        Slots = NewSlots(slotCount, startDaysFromNow),
    };

    /// <summary>
    /// An application on the fixture facility's first job with a proposed round on it, created by
    /// <see cref="TestBase.FacilityUser"/>. Leaves the caller signed out.
    /// </summary>
    private async Task<InterviewModel> ProposedInterview(int slotCount = 2, DbEntity.Clinician? applicationClinician = null)
    {
        var application = AddApplication((applicationClinician ?? Clinician).Id, Jobs[0].Id);
        SignInAs(FacilityUser.Id);
        var interview = await _sut.Propose(application.Id, NewProposal(slotCount));
        _notifications.ToClinicians.Clear();
        context.ChangeTracker.Clear();
        SignOut();
        return interview;
    }

    /// <summary>A further seat on the fixture facility with the given role.</summary>
    private DbEntity.FacilityUser AddSeat(FacilityUserRoleConstants role, bool isActive = true)
    {
        var seat = AddFacilityUser(Facility.Id);
        seat.Role = role;
        seat.IsActive = isActive;
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return seat;
    }
}
