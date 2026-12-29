using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Notification.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Services;

public interface IOfferService
{
    [QueryMethod]
    Task<ListItemsModel<OfferModel>> GetForApplication(Guid applicationId);
    [CommandMethod]
    Task<OfferModel> Create(Guid applicationId, CreateOfferModel model);
    [CommandMethod]
    Task<OfferModel> Extend(Guid offerId);
    [CommandMethod]
    Task<OfferModel> Rescind(Guid offerId);

    [QueryMethod]
    Task<ListItemsModel<ClinicianOfferModel>> GetForClinician();
    [CommandMethod]
    Task<ClinicianOfferModel> Accept(Guid offerId, OfferResponseModel model);
    [CommandMethod]
    Task<ClinicianOfferModel> Decline(Guid offerId, OfferResponseModel model);
}

/// <summary>
/// Offers on an application, both sides of them.
/// </summary>
/// <remarks>
/// <para>
/// <b>A draft is invisible.</b> An offer is created as <see cref="OfferStatusConstants.Draft"/> and
/// reaches the clinician only through <see cref="Extend"/>. The clinician-side reads exclude drafts
/// entirely rather than merely refusing to act on them, so an offer a recruiter is still wording
/// does not appear in somebody's portal at 2 a.m.
/// </para>
/// <para>
/// <b>Expiry is computed, not swept.</b> There is no scheduler here, so an
/// <see cref="OfferStatusConstants.Extended"/> offer past its <c>ExpiresOn</c> reads as
/// <see cref="OfferStatusConstants.Expired"/> at read time and cannot be accepted. See
/// <c>Offer.Utilities.Extensions.EffectiveStatus</c> for why the other statuses are left alone.
/// </para>
/// <para>
/// <b>Accepting does three things beyond the offer row</b>, and each is the point of the feature:
/// the application moves to <see cref="JobApplicationStatusConstants.Hired"/>, every other
/// <see cref="OfferStatusConstants.Extended"/> offer on the same application is rescinded (an
/// application cannot be accepted twice), and once the posting's <c>OpenPositions</c> are taken the
/// job is stamped <c>FilledDate</c> and moved to <see cref="JobStatusConstants.Filled"/>.
/// </para>
/// <para>
/// Authorization copies the application board rather than inventing a second scheme: the facility
/// comes from the caller's token, every id is re-checked against it (404 for unknown, 403 for
/// somebody else's), and writes pass <see cref="GetCallerOfferWriter"/>, which refuses a
/// deactivated seat and a <see cref="FacilityUserRoleConstants.Viewer"/>.
/// </para>
/// </remarks>
[ScopedLifetime]
public class OfferService : ServiceBase, IOfferService
{
    /// <summary>The seats that may write an offer. A <see cref="FacilityUserRoleConstants.Viewer"/> is read-only.</summary>
    private static readonly FacilityUserRoleConstants[] OfferWriteRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
    ];

    /// <summary>
    /// The stages extending an offer moves an application <i>up</i> from.
    /// <see cref="JobApplicationStatusConstants.Hired"/> is not walked backwards.
    /// </summary>
    private static readonly JobApplicationStatusConstants[] StagesBehindOffer =
    [
        JobApplicationStatusConstants.New,
        JobApplicationStatusConstants.Reviewed,
        JobApplicationStatusConstants.Interviewing,
    ];

    private readonly INotificationService _notificationService;

    public OfferService(IServiceConfiguration serviceConfiguration, INotificationService notificationService)
        : base(serviceConfiguration)
    {
        _notificationService = notificationService.ThrowIfArgumentNull();
    }

    public async Task<ListItemsModel<OfferModel>> GetForApplication(Guid applicationId)
    {
        var facilityId = await GetCallerFacilityId();
        await LoadFacilityApplication(applicationId, facilityId);

        var nowUtc = _dateService.CurrentDate;

        var items = await FacilityOffers(facilityId)
            .Where(x => x.JobApplicationId == applicationId)
            .OrderByDescending(x => x.CreatedTimestamp)
            .ToListAsync();

        return items
            .Select(x => x.ToModel(nowUtc))
            .ToListModel(new SearchCriteriaModel());
    }

    public async Task<OfferModel> Create(Guid applicationId, CreateOfferModel model)
    {
        model.Validate();

        var writer = await GetCallerOfferWriter();
        var application = await LoadFacilityApplication(applicationId, writer.FacilityId);

        // A withdrawn application is frozen, the same as it is on the board: drafting an offer for
        // somebody who has pulled out is not a state the pipeline should be able to reach.
        if (application.IsWithdrawn)
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        var entity = new DbEntity.Offer
        {
            JobApplicationId = applicationId,
            Status = OfferStatusConstants.Draft,
            CompValue = model.CompValue,
            CompUnit = model.CompUnit,
            StartDate = model.StartDate.ToDateTime(),
            DurationWeeks = model.DurationWeeks,
            HoursPerWeek = model.HoursPerWeek,
            ExpiresOn = model.ExpiresOn.ToDateTime(),
            Terms = model.Terms,
            CreatedByFacilityUserId = writer.Id,
            StatusChangedTimestamp = now,
        };

        _context.Offer.Add(entity);
        await _context.SaveChangesAsync();

        return (await LoadFacilityOffer(entity.Id, writer.FacilityId)).ToModel(now);
    }

    /// <summary>
    /// Sends a draft to the clinician and moves the application to
    /// <see cref="JobApplicationStatusConstants.Offer"/> if it is behind that stage.
    /// </summary>
    public async Task<OfferModel> Extend(Guid offerId)
    {
        var writer = await GetCallerOfferWriter();
        var entity = await LoadFacilityOffer(offerId, writer.FacilityId, tracked: true);

        if (entity.Status != OfferStatusConstants.Draft)
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        // An offer whose expiry has already passed would be extended and expired in the same
        // breath, which reads to the clinician as an offer that was never really made.
        if (entity.ExpiresOn is { } expiresOn && expiresOn < now)
            throw new RequestValidationException(
                nameof(DbEntity.Offer.ExpiresOn),
                "This offer's expiry date has passed. Update it before sending.");

        entity.Status = OfferStatusConstants.Extended;
        entity.ExtendedTimestamp = now;
        entity.StatusChangedTimestamp = now;

        var application = entity.JobApplication;
        if (StagesBehindOffer.Contains(application.Status))
        {
            application.Status = JobApplicationStatusConstants.Offer;
            application.StatusChangedTimestamp = now;
        }

        await _context.SaveChangesAsync();

        await _notificationService.NotifyClinician(application.ClinicianId, new NotificationMessage
        {
            Category = NotificationCategoryConstants.OfferExtended,
            Title = "You have an offer",
            Body = application.Job.Title,
            Data =
            {
                ["offerId"] = entity.Id.ToString(),
                ["applicationId"] = entity.JobApplicationId.ToString(),
            },
        });

        return entity.ToModel(now);
    }

    /// <summary>
    /// Pulls an offer back. A draft can be rescinded too — a draft nobody will ever send is still a
    /// row on the application, and rescinding it says so rather than deleting the record that it
    /// existed.
    /// </summary>
    public async Task<OfferModel> Rescind(Guid offerId)
    {
        var writer = await GetCallerOfferWriter();
        var entity = await LoadFacilityOffer(offerId, writer.FacilityId, tracked: true);

        if (entity.Status is not (OfferStatusConstants.Draft or OfferStatusConstants.Extended))
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;
        var wasExtended = entity.Status == OfferStatusConstants.Extended;

        entity.Status = OfferStatusConstants.Rescinded;
        entity.StatusChangedTimestamp = now;

        await _context.SaveChangesAsync();

        // Only an offer the clinician had actually seen is worth telling them about; a rescinded
        // draft was never theirs to know about.
        if (wasExtended)
        {
            await _notificationService.NotifyClinician(entity.JobApplication.ClinicianId, new NotificationMessage
            {
                Category = NotificationCategoryConstants.OfferExtended,
                Title = "An offer has been withdrawn",
                Body = entity.JobApplication.Job.Title,
                Data =
                {
                    ["offerId"] = entity.Id.ToString(),
                    ["applicationId"] = entity.JobApplicationId.ToString(),
                },
            });
        }

        return entity.ToModel(now);
    }

    public async Task<ListItemsModel<ClinicianOfferModel>> GetForClinician()
    {
        var clinicianId = _userContextService.UserId;
        await EnsureClinicianExists(clinicianId);

        var nowUtc = _dateService.CurrentDate;

        var items = await ClinicianOffers(clinicianId)
            .OrderByDescending(x => x.ExtendedTimestamp ?? x.CreatedTimestamp)
            .ToListAsync();

        return items
            .Select(x => x.ToClinicianModel(nowUtc))
            .ToListModel(new SearchCriteriaModel());
    }

    public async Task<ClinicianOfferModel> Accept(Guid offerId, OfferResponseModel model)
    {
        model.Validate();

        var entity = await LoadClinicianOffer(offerId, _userContextService.UserId, tracked: true);

        // A withdrawn application is frozen, same as OfferService.Create and
        // JobApplicationService.UpdateApplicationStatus: withdrawal is the clinician's own
        // statement that they are out, and an offer left Extended after that should not still be
        // acceptable.
        if (entity.JobApplication.IsWithdrawn)
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        if (!entity.IsLiveWithClinician(now))
            throw new ForbiddenException();

        entity.Status = OfferStatusConstants.Accepted;
        entity.RespondedTimestamp = now;
        entity.StatusChangedTimestamp = now;
        entity.ClinicianResponseNote = model.ClinicianResponseNote;

        var application = entity.JobApplication;
        application.Status = JobApplicationStatusConstants.Hired;
        application.StatusChangedTimestamp = now;

        await RescindCompetingOffers(entity, now);
        await FillJobIfPositionsExhausted(application, now);

        await _context.SaveChangesAsync();

        await NotifyFacilityOfResponse(entity, "An offer was accepted");

        return entity.ToClinicianModel(now);
    }

    public async Task<ClinicianOfferModel> Decline(Guid offerId, OfferResponseModel model)
    {
        model.Validate();

        var entity = await LoadClinicianOffer(offerId, _userContextService.UserId, tracked: true);

        // Same guard as Accept: a withdrawn clinician should not still be responding to offers at
        // all, not just be blocked from the one response that advances the application.
        if (entity.JobApplication.IsWithdrawn)
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;

        if (!entity.IsLiveWithClinician(now))
            throw new ForbiddenException();

        entity.Status = OfferStatusConstants.Declined;
        entity.RespondedTimestamp = now;
        entity.StatusChangedTimestamp = now;
        entity.ClinicianResponseNote = model.ClinicianResponseNote;

        // The application is deliberately left where it is. Declining an offer is not a withdrawal,
        // and whether the facility archives the applicant, re-offers or goes back to interviewing
        // is the facility's decision to record.
        await _context.SaveChangesAsync();

        await NotifyFacilityOfResponse(entity, "An offer was declined");

        return entity.ToClinicianModel(now);
    }

    /// <summary>
    /// An application can only be accepted once, so every other live offer on it is pulled the
    /// moment one is taken. They are marked <see cref="OfferStatusConstants.Rescinded"/> rather
    /// than deleted — the facility's record of what it offered stays intact — and rescinded rather
    /// than expired because the facility's own acceptance is what ended them, not a date.
    /// </summary>
    private async Task RescindCompetingOffers(DbEntity.Offer accepted, DateTime now)
    {
        var competing = await _context.Offer
            .Where(x => x.JobApplicationId == accepted.JobApplicationId
                && x.Id != accepted.Id
                && x.Status == OfferStatusConstants.Extended)
            .ToListAsync();

        foreach (var offer in competing)
        {
            offer.Status = OfferStatusConstants.Rescinded;
            offer.StatusChangedTimestamp = now;
        }
    }

    /// <summary>
    /// Stamps the posting filled once its <c>OpenPositions</c> are taken.
    /// </summary>
    /// <remarks>
    /// <c>FilledDate</c> is stamped once (<c>??=</c>) because <c>PostedDate</c> → <c>FilledDate</c>
    /// is the whole of the time-to-fill measure, and a re-stamp would rewrite history. The
    /// <see cref="JobStatusConstants"/> move alongside it is the part worth arguing about: a
    /// posting whose seats are all taken but which is still
    /// <see cref="JobStatusConstants.Published"/> keeps collecting applications nobody can act on.
    /// Only a live posting is moved — a draft or a closed one is left exactly as the facility left
    /// it.
    /// </remarks>
    private async Task FillJobIfPositionsExhausted(DbEntity.JobApplication application, DateTime now)
    {
        var job = application.Job;

        var hired = await _context.JobApplication
            .AsNoTracking()
            .CountAsync(x => x.JobId == job.Id
                && x.Id != application.Id
                && x.Status == JobApplicationStatusConstants.Hired);

        if (hired + 1 < job.OpenPositions) return;

        job.FilledDate ??= now;

        if (job.Status is JobStatusConstants.Published or JobStatusConstants.Paused)
            job.Status = JobStatusConstants.Filled;
    }

    /// <summary>
    /// Tells the facility user who wrote the offer how it was answered. The response is already
    /// committed, which is why <c>INotificationService</c> owns the decision not to throw.
    /// </summary>
    private async Task NotifyFacilityOfResponse(DbEntity.Offer entity, string title)
    {
        if (entity.CreatedByFacilityUserId is not { } facilityUserId) return;

        await _notificationService.NotifyFacilityUser(facilityUserId, new NotificationMessage
        {
            Category = NotificationCategoryConstants.OfferResponse,
            Title = title,
            Body = $"{entity.JobApplication.Clinician.FirstName} {entity.JobApplication.Clinician.LastName}",
            Data =
            {
                ["offerId"] = entity.Id.ToString(),
                ["applicationId"] = entity.JobApplicationId.ToString(),
                ["status"] = entity.Status.ToString(),
            },
        });
    }

    private IQueryable<DbEntity.Offer> FacilityOffers(Guid facilityId)
        => _context.Offer
            .AsNoTracking()
            .WithOfferIncludes()
            .Where(x => x.JobApplication.Job.FacilityId == facilityId);

    /// <summary>
    /// The clinician's own offers, <b>drafts excluded</b>. A draft is the facility's working copy
    /// and the clinician is not told it exists.
    /// </summary>
    private IQueryable<DbEntity.Offer> ClinicianOffers(Guid clinicianId)
        => _context.Offer
            .AsNoTracking()
            .WithOfferIncludes()
            .Where(x => x.JobApplication.ClinicianId == clinicianId && x.Status != OfferStatusConstants.Draft);

    private async Task<DbEntity.Offer> LoadFacilityOffer(Guid offerId, Guid facilityId, bool tracked = false)
    {
        var source = _context.Offer.WithOfferIncludes();
        source = tracked ? source.AsTracking() : source.AsNoTracking();

        var entity = await source
            .FirstOrDefaultAsync(x => x.Id == offerId)
            .ThrowIfNotFoundAsync(nameof(_context.Offer));

        if (entity.JobApplication.Job.FacilityId != facilityId)
            throw new ForbiddenException();

        return entity;
    }

    /// <summary>
    /// The clinician's own offer. A draft is a 404 rather than a 403: the clinician is not entitled
    /// to learn that the facility is drafting something.
    /// </summary>
    private async Task<DbEntity.Offer> LoadClinicianOffer(Guid offerId, Guid clinicianId, bool tracked = false)
    {
        var source = _context.Offer.WithOfferIncludes();
        source = tracked ? source.AsTracking() : source.AsNoTracking();

        var entity = await source
            .Where(x => x.Status != OfferStatusConstants.Draft)
            .FirstOrDefaultAsync(x => x.Id == offerId)
            .ThrowIfNotFoundAsync(nameof(_context.Offer));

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
    /// The caller, refused unless their seat may write an offer. A deactivated seat is refused
    /// whatever its role.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerOfferWriter()
    {
        var facilityUser = await GetCallerFacilityUser();

        if (!facilityUser.IsActive || !OfferWriteRoles.Contains(facilityUser.Role))
            throw new ForbiddenException();

        return facilityUser;
    }

    private async Task EnsureClinicianExists(Guid clinicianId)
        => await _context.Clinician
            .AsNoTracking()
            .AnyAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));
}
