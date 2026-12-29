using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Services;

public interface IInterviewService
{
    [QueryMethod]
    Task<ListItemsModel<InterviewModel>> GetForApplication(Guid applicationId);
    [QueryMethod]
    Task<ListItemsModel<InterviewModel>> GetUpcoming(int take = 25);
    [CommandMethod]
    Task<InterviewModel> Propose(Guid applicationId, ProposeInterviewModel model);
    [CommandMethod]
    Task<InterviewModel> Reschedule(Guid interviewId, RescheduleInterviewModel model);
    [CommandMethod]
    Task<InterviewModel> Cancel(Guid interviewId, InterviewOutcomeModel model);
    [CommandMethod]
    Task<InterviewModel> Complete(Guid interviewId, InterviewOutcomeModel model);
    [CommandMethod]
    Task<InterviewModel> MarkNoShow(Guid interviewId, InterviewOutcomeModel model);

    [QueryMethod]
    Task<ListItemsModel<ClinicianInterviewModel>> GetForClinician();
    [CommandMethod]
    Task<ClinicianInterviewModel> SelectSlot(Guid interviewId, SelectInterviewSlotModel model);
    [CommandMethod]
    Task<ClinicianInterviewModel> Decline(Guid interviewId, DeclineInterviewModel model);
}

/// <summary>
/// Interview scheduling, both sides of it.
/// </summary>
/// <remarks>
/// <para>
/// <b>Slot selection is the clinician's alone.</b> The facility proposes two to five times and
/// nothing on the facility surface can pick one — <see cref="SelectSlot"/> is the only method that
/// writes <c>InterviewSlot.IsSelected</c> and <c>Interview.ScheduledStart</c>, and it runs against
/// <c>_userContextService.UserId</c> matching the application's own clinician. A recruiter who
/// wants a specific time proposes that one time and no other.
/// </para>
/// <para>
/// <b>Nothing here is ever deleted.</b> A declined, cancelled, completed or no-show round stays on
/// the record with its slots, because the application timeline is made of exactly these rows and a
/// pipeline that forgets a declined interview reads as though it never happened. The unselected
/// slots survive a reschedule for the same reason.
/// </para>
/// <para>
/// Authorization copies the application board rather than inventing a second scheme: the facility
/// comes from the caller's token, <see cref="LoadFacilityInterview"/> re-checks that the round
/// hangs off a posting the caller's facility owns (404 for unknown, 403 for somebody else's), and
/// every write additionally passes <see cref="GetCallerInterviewWriter"/>, which refuses a
/// deactivated seat and a <see cref="FacilityUserRoleConstants.Viewer"/>. Reads, including
/// <see cref="GetUpcoming"/>, are open to every seat.
/// </para>
/// </remarks>
[ScopedLifetime]
public class InterviewService : ServiceBase, IInterviewService
{
    /// <summary>The seats that may schedule. A <see cref="FacilityUserRoleConstants.Viewer"/> is read-only.</summary>
    private static readonly FacilityUserRoleConstants[] InterviewWriteRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
    ];

    /// <summary>
    /// The stages an interview invitation moves an application <i>up</i> from. Anything further
    /// along (<see cref="JobApplicationStatusConstants.Offer"/>,
    /// <see cref="JobApplicationStatusConstants.Hired"/>) is not walked backwards by scheduling
    /// another round.
    /// </summary>
    private static readonly JobApplicationStatusConstants[] StagesBehindInterviewing =
    [
        JobApplicationStatusConstants.New,
        JobApplicationStatusConstants.Reviewed,
    ];

    /// <summary>How long after a start time an interview still counts as "upcoming" on the dashboard.</summary>
    private static readonly TimeSpan UpcomingGracePeriod = TimeSpan.FromHours(2);

    private const int MaxUpcoming = 200;

    private readonly INotificationService _notificationService;

    public InterviewService(IServiceConfiguration serviceConfiguration, INotificationService notificationService)
        : base(serviceConfiguration)
    {
        _notificationService = notificationService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<InterviewModel>> GetForApplication(Guid applicationId)
    {
        var facilityId = await GetCallerFacilityId();
        await LoadFacilityApplication(applicationId, facilityId);

        var items = await FacilityInterviews(facilityId)
            .Where(x => x.JobApplicationId == applicationId)
            .OrderBy(x => x.Round)
            .ThenBy(x => x.CreatedTimestamp)
            .ToListAsync();

        return items
            .Select(x => x.ToModel())
            .ToListModel(new SearchCriteriaModel());
    }

    /// <summary>
    /// The facility's schedule. A proposed round with no time picked yet sorts last rather than
    /// being dropped: an invitation nobody has answered is the one a recruiter most needs to see.
    /// </summary>
    public async Task<ListItemsModel<InterviewModel>> GetUpcoming(int take = 25)
    {
        var facilityId = await GetCallerFacilityId();
        var cutoff = _dateService.CurrentDate - UpcomingGracePeriod;

        var items = await FacilityInterviews(facilityId)
            .Where(x => x.Status == InterviewStatusConstants.Proposed
                || x.Status == InterviewStatusConstants.Confirmed
                || x.Status == InterviewStatusConstants.Rescheduled)
            .Where(x => x.ScheduledStart == null || x.ScheduledStart >= cutoff)
            .OrderBy(x => x.ScheduledStart ?? DateTime.MaxValue)
            .ThenBy(x => x.CreatedTimestamp)
            .Take(Math.Clamp(take, 1, MaxUpcoming))
            .ToListAsync();

        return items
            .Select(x => x.ToModel())
            .ToListModel(new SearchCriteriaModel());
    }

    /// <summary>
    /// Creates the round and the times on offer, and moves the application to
    /// <see cref="JobApplicationStatusConstants.Interviewing"/> if it is behind that stage —
    /// inviting somebody to interview <i>is</i> the stage change, and leaving the pipeline saying
    /// "Reviewed" while an invitation is out is how a board loses track of its own applicants.
    /// </summary>
    public async Task<InterviewModel> Propose(Guid applicationId, ProposeInterviewModel model)
    {
        model.Validate();

        var writer = await GetCallerInterviewWriter();
        var application = await LoadFacilityApplication(applicationId, writer.FacilityId, tracked: true);

        // A withdrawn application is frozen. Withdrawal is the clinician's statement about their
        // own availability, and JobApplicationService refuses to move a withdrawn row for the same
        // reason.
        if (application.IsWithdrawn)
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        var lastRound = await _context.Interview
            .AsNoTracking()
            .Where(x => x.JobApplicationId == applicationId)
            .Select(x => (int?)x.Round)
            .MaxAsync();

        var entity = new DbEntity.Interview
        {
            JobApplicationId = applicationId,
            Round = (lastRound ?? 0) + 1,
            Mode = model.Mode,
            Status = InterviewStatusConstants.Proposed,
            DurationMinutes = model.DurationMinutes,
            Location = model.Location,
            MeetingUrl = model.MeetingUrl,
            FacilityNote = model.FacilityNote,
            CreatedByFacilityUserId = writer.Id,
            StatusChangedTimestamp = now,
        };

        _context.Interview.Add(entity);
        AddSlots(entity, model.Slots);

        if (StagesBehindInterviewing.Contains(application.Status))
        {
            application.Status = JobApplicationStatusConstants.Interviewing;
            application.StatusChangedTimestamp = now;
        }

        await _context.SaveChangesAsync();

        await NotifyClinicianOfInvitation(entity, application, "You have an interview invitation");

        return (await LoadFacilityInterview(entity.Id, writer.FacilityId)).ToModel();
    }

    public async Task<InterviewModel> Reschedule(Guid interviewId, RescheduleInterviewModel model)
    {
        model.Validate();

        var writer = await GetCallerInterviewWriter();
        var entity = await LoadFacilityInterview(interviewId, writer.FacilityId, tracked: true);

        if (!entity.Status.IsOpen())
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        // The times already offered stay, with their selection cleared: a reschedule is a fresh
        // offer of times, not a rewrite of what the clinician was shown last week.
        foreach (var slot in entity.SlotList)
            slot.IsSelected = false;

        AddSlots(entity, model.Slots);

        if (model.Mode is { } mode) entity.Mode = mode;
        if (model.DurationMinutes is { } duration) entity.DurationMinutes = duration;
        if (model.Location is not null) entity.Location = model.Location.Length == 0 ? null : model.Location;
        if (model.MeetingUrl is not null) entity.MeetingUrl = model.MeetingUrl.Length == 0 ? null : model.MeetingUrl;
        if (model.FacilityNote is not null) entity.FacilityNote = model.FacilityNote.Length == 0 ? null : model.FacilityNote;

        entity.ScheduledStart = null;
        entity.Status = InterviewStatusConstants.Rescheduled;
        entity.StatusChangedTimestamp = now;

        await _context.SaveChangesAsync();

        await NotifyClinicianOfInvitation(entity, entity.JobApplication, "Your interview has been rescheduled");

        return (await LoadFacilityInterview(interviewId, writer.FacilityId)).ToModel();
    }

    public Task<InterviewModel> Cancel(Guid interviewId, InterviewOutcomeModel model)
        => ApplyOutcome(interviewId, model, InterviewStatusConstants.Cancelled, Utilities.Extensions.OpenStatuses);

    public Task<InterviewModel> Complete(Guid interviewId, InterviewOutcomeModel model)
        => ApplyOutcome(interviewId, model, InterviewStatusConstants.Completed, Utilities.Extensions.OpenStatuses);

    /// <summary>
    /// Only a <see cref="InterviewStatusConstants.Confirmed"/> round can be a no-show: there is
    /// nothing to fail to attend until the clinician has picked a time.
    /// </summary>
    public Task<InterviewModel> MarkNoShow(Guid interviewId, InterviewOutcomeModel model)
        => ApplyOutcome(interviewId, model, InterviewStatusConstants.NoShow, [InterviewStatusConstants.Confirmed]);

    public async Task<ListItemsModel<ClinicianInterviewModel>> GetForClinician()
    {
        var clinicianId = _userContextService.UserId;
        await EnsureClinicianExists(clinicianId);

        var items = await _context.Interview
            .AsNoTracking()
            .WithInterviewIncludes()
            .Where(x => x.JobApplication.ClinicianId == clinicianId)
            .OrderByDescending(x => x.ScheduledStart ?? x.CreatedTimestamp)
            .ThenByDescending(x => x.CreatedTimestamp)
            .ToListAsync();

        return items
            .Select(x => x.ToClinicianModel())
            .ToListModel(new SearchCriteriaModel());
    }

    /// <summary>
    /// The clinician picks their time. This is the only place <c>Interview.ScheduledStart</c> is
    /// ever written, and it moves the round to <see cref="InterviewStatusConstants.Confirmed"/>.
    /// </summary>
    public async Task<ClinicianInterviewModel> SelectSlot(Guid interviewId, SelectInterviewSlotModel model)
    {
        model.Validate();

        var entity = await LoadClinicianInterview(interviewId, _userContextService.UserId, tracked: true);

        if (!entity.Status.IsAwaitingClinician())
            throw new ForbiddenException();

        var selected = entity.SlotList.FirstOrDefault(x => x.Id == model.InterviewSlotId)
            ?? throw new EntityNotFoundException(nameof(_context.InterviewSlot));

        var now = _dateService.CurrentDate;

        foreach (var slot in entity.SlotList)
            slot.IsSelected = slot.Id == selected.Id;

        // The chosen slot's own length wins over whatever the round was drafted with: it is the
        // one the clinician was shown against that time.
        entity.ScheduledStart = selected.ProposedStart;
        entity.DurationMinutes = selected.DurationMinutes;
        entity.Status = InterviewStatusConstants.Confirmed;
        entity.StatusChangedTimestamp = now;

        if (!string.IsNullOrWhiteSpace(model.ClinicianNote))
            entity.ClinicianNote = model.ClinicianNote;

        await _context.SaveChangesAsync();

        await NotifyFacilityOfResponse(entity, "An interview time has been confirmed");

        return entity.ToClinicianModel();
    }

    /// <summary>
    /// The clinician turns the round down. The row stays — a declined interview is part of what
    /// happened on this application, and deleting it would leave the facility looking at a pipeline
    /// that never mentions the invitation it sent.
    /// </summary>
    public async Task<ClinicianInterviewModel> Decline(Guid interviewId, DeclineInterviewModel model)
    {
        model.Validate();

        var entity = await LoadClinicianInterview(interviewId, _userContextService.UserId, tracked: true);

        if (!entity.Status.IsOpen())
            throw new ForbiddenException();

        entity.Status = InterviewStatusConstants.Declined;
        entity.ScheduledStart = null;
        entity.StatusChangedTimestamp = _dateService.CurrentDate;

        if (model.ClinicianNote is not null)
            entity.ClinicianNote = model.ClinicianNote.Length == 0 ? null : model.ClinicianNote;

        foreach (var slot in entity.SlotList)
            slot.IsSelected = false;

        await _context.SaveChangesAsync();

        await NotifyFacilityOfResponse(entity, "An interview invitation was declined");

        return entity.ToClinicianModel();
    }

    /// <summary>
    /// The three facility-side endings, written once. The target status is the route's verb, not a
    /// field on the body, so a client cannot post "complete" and mean "cancelled".
    /// </summary>
    private async Task<InterviewModel> ApplyOutcome(
        Guid interviewId,
        InterviewOutcomeModel model,
        InterviewStatusConstants target,
        InterviewStatusConstants[] allowedFrom)
    {
        model.Validate();

        var writer = await GetCallerInterviewWriter();
        var entity = await LoadFacilityInterview(interviewId, writer.FacilityId, tracked: true);

        if (!allowedFrom.Contains(entity.Status))
            throw new ForbiddenException();

        entity.Status = target;
        entity.StatusChangedTimestamp = _dateService.CurrentDate;

        // A null note leaves the existing one alone; an empty string clears it.
        if (model.FacilityNote is not null)
            entity.FacilityNote = model.FacilityNote.Length == 0 ? null : model.FacilityNote;

        await _context.SaveChangesAsync();

        return (await LoadFacilityInterview(interviewId, writer.FacilityId)).ToModel();
    }

    private void AddSlots(DbEntity.Interview entity, List<InterviewSlotRequestModel> slots)
    {
        foreach (var slot in slots)
        {
            var row = new DbEntity.InterviewSlot
            {
                InterviewId = entity.Id,
                ProposedStart = slot.ProposedStart.ToDateTime(),
                DurationMinutes = slot.DurationMinutes,
                IsSelected = false,
            };

            _context.InterviewSlot.Add(row);
            entity.SlotList.Add(row);
        }
    }

    /// <summary>
    /// Tells the clinician there are times waiting for them. The round is already written, and a
    /// facility user must not see a failed request because a push could not be delivered — which
    /// is why <c>INotificationService</c> swallows its own failures rather than this call site
    /// guarding against them.
    /// </summary>
    private async Task NotifyClinicianOfInvitation(DbEntity.Interview entity, DbEntity.JobApplication application, string title)
    {
        await _notificationService.NotifyClinician(application.ClinicianId, new NotificationMessage
        {
            Category = NotificationCategoryConstants.InterviewInvite,
            Title = title,
            Body = application.Job.Title,
            Data =
            {
                ["interviewId"] = entity.Id.ToString(),
                ["applicationId"] = entity.JobApplicationId.ToString(),
                ["status"] = entity.Status.ToString(),
            },
        });
    }

    /// <summary>
    /// Tells the facility user who set the round up how the clinician answered. There is no
    /// separate "interview response" category: the tap target is the same interview either way,
    /// and a category the client has to map onto the same screen is a category that only exists to
    /// be enumerated.
    /// </summary>
    private async Task NotifyFacilityOfResponse(DbEntity.Interview entity, string title)
    {
        if (entity.CreatedByFacilityUserId is not { } facilityUserId) return;

        await _notificationService.NotifyFacilityUser(facilityUserId, new NotificationMessage
        {
            Category = NotificationCategoryConstants.InterviewInvite,
            Title = title,
            Body = $"{entity.JobApplication.Clinician.FirstName} {entity.JobApplication.Clinician.LastName}",
            Data =
            {
                ["interviewId"] = entity.Id.ToString(),
                ["applicationId"] = entity.JobApplicationId.ToString(),
                ["status"] = entity.Status.ToString(),
            },
        });
    }

    private IQueryable<DbEntity.Interview> FacilityInterviews(Guid facilityId)
        => _context.Interview
            .AsNoTracking()
            .WithInterviewIncludes()
            .Where(x => x.JobApplication.Job.FacilityId == facilityId);

    private async Task<DbEntity.Interview> LoadFacilityInterview(Guid interviewId, Guid facilityId, bool tracked = false)
    {
        var source = _context.Interview.WithInterviewIncludes();
        source = tracked ? source.AsTracking() : source.AsNoTracking();

        var entity = await source
            .FirstOrDefaultAsync(x => x.Id == interviewId)
            .ThrowIfNotFoundAsync(nameof(_context.Interview));

        // Unknown is a 404, somebody else's is a 403 — collapsing the two would be tidier and
        // would also stop a client ever telling a bug from a permissions problem.
        if (entity.JobApplication.Job.FacilityId != facilityId)
            throw new ForbiddenException();

        return entity;
    }

    private async Task<DbEntity.Interview> LoadClinicianInterview(Guid interviewId, Guid clinicianId, bool tracked = false)
    {
        var source = _context.Interview.WithInterviewIncludes();
        source = tracked ? source.AsTracking() : source.AsNoTracking();

        var entity = await source
            .FirstOrDefaultAsync(x => x.Id == interviewId)
            .ThrowIfNotFoundAsync(nameof(_context.Interview));

        if (entity.JobApplication.ClinicianId != clinicianId)
            throw new ForbiddenException();

        return entity;
    }

    private async Task<DbEntity.JobApplication> LoadFacilityApplication(Guid applicationId, Guid facilityId, bool tracked = false)
    {
        var source = _context.JobApplication.Include(x => x.Job).AsQueryable();
        source = tracked ? source.AsTracking() : source.AsNoTracking();

        var entity = await source
            .FirstOrDefaultAsync(x => x.Id == applicationId)
            .ThrowIfNotFoundAsync(nameof(_context.JobApplication));

        if (entity.Job.FacilityId != facilityId)
            throw new ForbiddenException();

        return entity;
    }

    private async Task<DbEntity.FacilityUser> GetCallerFacilityUser()
    {
        var facilityUser = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (facilityUser is null)
            throw new ForbiddenException();

        return facilityUser;
    }

    private async Task<Guid> GetCallerFacilityId()
        => (await GetCallerFacilityUser()).FacilityId;

    /// <summary>
    /// The caller, refused unless their seat may schedule. A deactivated seat is refused whatever
    /// its role: deactivating somebody has to take their writes away the moment it happens, not
    /// whenever their token next expires.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerInterviewWriter()
    {
        var facilityUser = await GetCallerFacilityUser();

        if (!facilityUser.IsActive || !InterviewWriteRoles.Contains(facilityUser.Role))
            throw new ForbiddenException();

        return facilityUser;
    }

    private async Task EnsureClinicianExists(Guid clinicianId)
        => await _context.Clinician
            .AsNoTracking()
            .AnyAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));
}
