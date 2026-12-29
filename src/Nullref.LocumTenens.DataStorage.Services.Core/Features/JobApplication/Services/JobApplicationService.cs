using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Services;

public interface IJobApplicationService
{
    [QueryMethod]
    Task<PaginatedResponseModel<JobApplicationListModel>> Get(JobApplicationListQueryModel query);
    [QueryMethod]
    Task<JobApplicationModel> GetApplication(Guid applicationId);
    [QueryMethod]
    Task<ClinicianDocumentContentModel> GetApplicationResume(Guid applicationId);
    [CommandMethod]
    Task<JobApplicationModel> UpdateApplicationStatus(Guid applicationId, UpdateJobApplicationStatusModel model);
    [CommandMethod]
    Task<JobApplicationModel> UpdateApplicationArchived(Guid applicationId, bool isArchived);
    [QueryMethod]
    Task<FacilityDashboardModel> GetFacilityDashboard();
    [QueryMethod]
    Task<ListItemsModel<ClinicianApplicationModel>> GetClinicianApplications();
    [QueryMethod]
    Task<ClinicianDashboardModel> GetClinicianDashboard();
}

/// <summary>
/// The read and workflow side of an application. <i>Writing</i> one is the clinician's act and
/// stays on <c>ClinicianService</c> (<c>ApplyJob</c>, <c>WithdrawApplication</c>), where the rest
/// of their job actions live; everything a facility does with an application after it lands is
/// here, along with both dashboards.
/// </summary>
/// <remarks>
/// Authorization copies the job write endpoints rather than inventing a second scheme: the
/// facility comes from the caller's token via <see cref="GetCallerFacilityUser"/>, never from the
/// request, and every single-application method re-checks that the application's job belongs to
/// that facility before returning anything. That check is what stops one facility reading
/// another's applicants by guessing an id.
/// </remarks>
[ScopedLifetime]
public class JobApplicationService : ServiceBase, IJobApplicationService
{
    private const int RecentApplicationsCount = 8;
    private const int TopJobsCount = 5;
    private const int ClinicianRecentCount = 5;
    private const int ClinicianSuggestionCount = 6;

    /// <summary>Fallback content type for a resume download — mirrors <c>ClinicianDocumentService</c>'s.</summary>
    private const string DefaultContentType = "application/octet-stream";

    private static readonly JobApplicationStatusConstants[] AllStatuses =
        Enum.GetValues<JobApplicationStatusConstants>();

    private readonly IMessageService _messageService;

    public JobApplicationService(IServiceConfiguration serviceConfiguration, IMessageService messageService)
        : base(serviceConfiguration)
    {
        _messageService = messageService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<JobApplicationListModel>> Get(JobApplicationListQueryModel query)
    {
        query.Validate();

        var facilityUser = await GetCallerFacilityUser();
        var lambda = ApplyFilters(FacilityApplications(facilityUser.FacilityId).WithCardIncludes(), query);

        // The compact filter cannot run in SQL: the path comes from the planner's rules, which are
        // evaluated in memory. So it first resolves the paths for every application the other
        // filters leave (one batched load, see LicensePathCalculator), then narrows the real query
        // to the matching ids. The per-card chips below reuse those paths instead of recomputing.
        Dictionary<Guid, LicensePathConstants>? knownPaths = null;
        if (query.CompactEligible is { } compactEligible)
        {
            var targets = await ApplyFilters(FacilityApplications(facilityUser.FacilityId), query)
                .Select(x => new LicensePathTarget(x.Id, x.ClinicianId, x.Job.DisciplineId, x.Job.StateId))
                .ToListAsync();

            knownPaths = await LicensePathCalculator.Calculate(_context, targets, _dateService.CurrentDate);

            var matchingIds = knownPaths
                .Where(x => LicensePathCalculator.IsLicensedOrCompactEligible(x.Value) == compactEligible)
                .Select(x => x.Key)
                .ToList();

            lambda = lambda.Where(x => matchingIds.Contains(x.Id));
        }

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        var page = await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);

        page.Items = await AttachLicensePaths(page.Items, knownPaths);

        return page;
    }

    /// <summary>
    /// Opening an application is what marks it read: the first facility user to look sets
    /// <c>ViewedTimestamp</c> and promotes a still-New row to Reviewed. That is why this is the one
    /// read in the service that tracks its entity rather than using <c>AsNoTracking</c>.
    /// </summary>
    public async Task<JobApplicationModel> GetApplication(Guid applicationId)
    {
        var facilityUser = await GetCallerFacilityUser();

        var entity = await _context.JobApplication
            .WithDetailIncludes()
            .FirstOrDefaultAsync(x => x.Id == applicationId)
            .ThrowIfNotFoundAsync(nameof(_context.JobApplication));

        EnsureOwnedByFacility(entity, facilityUser.FacilityId);

        if (entity.ViewedTimestamp is null)
        {
            var now = _dateService.CurrentDate;
            entity.ViewedTimestamp = now;

            if (entity.Status == JobApplicationStatusConstants.New)
            {
                entity.Status = JobApplicationStatusConstants.Reviewed;
                entity.StatusChangedTimestamp = now;
            }

            await _context.SaveChangesAsync();
        }

        var model = entity.ToModel();
        model.ClinicianHasResume = await HasCurrentResume(entity.ClinicianId);
        return model;
    }

    /// <summary>
    /// Streams the applicant's current resume, the same bytes <c>ClinicianDocumentService</c>
    /// would hand the clinician themselves. Deliberately routed through the application rather
    /// than a clinician id — see the remarks on <see cref="ClinicianDocumentController"/> for why
    /// that route does not exist. Ownership is re-checked here exactly like every other
    /// single-application method: a facility can only ever reach a resume attached to one of its
    /// own applicants.
    /// </summary>
    public async Task<ClinicianDocumentContentModel> GetApplicationResume(Guid applicationId)
    {
        var facilityUser = await GetCallerFacilityUser();

        var entity = await _context.JobApplication
            .AsNoTracking()
            .Include(x => x.Job)
            .FirstOrDefaultAsync(x => x.Id == applicationId)
            .ThrowIfNotFoundAsync(nameof(_context.JobApplication));

        EnsureOwnedByFacility(entity, facilityUser.FacilityId);

        var document = await _context.ClinicianDocument
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.ClinicianId == entity.ClinicianId
                && x.DocumentType == DocumentTypeConstants.Resume
                && x.IsCurrent)
            .ThrowIfNotFoundAsync(nameof(_context.ClinicianDocument));

        return new ClinicianDocumentContentModel
        {
            Content = document.Content,
            FileName = document.FileName,
            ContentType = string.IsNullOrWhiteSpace(document.ContentType) ? DefaultContentType : document.ContentType,
        };
    }

    public async Task<JobApplicationModel> UpdateApplicationStatus(Guid applicationId, UpdateJobApplicationStatusModel model)
    {
        model.Validate();

        var facilityUser = await GetCallerApplicationWriter();

        var entity = await _context.JobApplication
            .WithDetailIncludes()
            .FirstOrDefaultAsync(x => x.Id == applicationId)
            .ThrowIfNotFoundAsync(nameof(_context.JobApplication));

        EnsureOwnedByFacility(entity, facilityUser.FacilityId);

        // A withdrawn application is frozen. Withdrawal is the clinician's statement about their
        // own availability and the facility does not get to overrule it by dragging the card.
        if (entity.IsWithdrawn)
            throw new ForbiddenException();

        var now = _dateService.CurrentDate;
        var stageMoved = entity.Status != model.Status;

        if (stageMoved)
        {
            entity.Status = model.Status;
            entity.StatusChangedTimestamp = now;
        }

        entity.ViewedTimestamp ??= now;

        // A null note means "leave it alone"; an empty one means "clear it". See the model.
        if (model.FacilityNote != null)
            entity.FacilityNote = model.FacilityNote.Length == 0 ? null : model.FacilityNote;

        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    /// <summary>
    /// Files an application away, or brings it back. Deliberately not a stage — the application
    /// keeps whatever stage it had reached, so "we archived them at Interviewing" survives, which
    /// is exactly the part worth knowing when the same person applies again next year.
    /// </summary>
    public async Task<JobApplicationModel> UpdateApplicationArchived(Guid applicationId, bool isArchived)
    {
        var facilityUser = await GetCallerApplicationWriter();

        var entity = await _context.JobApplication
            .WithDetailIncludes()
            .FirstOrDefaultAsync(x => x.Id == applicationId)
            .ThrowIfNotFoundAsync(nameof(_context.JobApplication));

        EnsureOwnedByFacility(entity, facilityUser.FacilityId);

        entity.IsArchived = isArchived;
        entity.ArchivedTimestamp = isArchived ? _dateService.CurrentDate : null;
        entity.ViewedTimestamp ??= _dateService.CurrentDate;

        await _context.SaveChangesAsync();

        return entity.ToModel();
    }

    public async Task<FacilityDashboardModel> GetFacilityDashboard()
    {
        var facilityUser = await GetCallerFacilityUser();
        var facilityId = facilityUser.FacilityId;

        var facility = await _context.Facility
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        var activeJobCount = await _context.Job
            .AsNoTracking()
            .CountAsync(x => x.FacilityId == facilityId && x.IsActive && !x.IsDeleted);

        // One projection covering every counter on the screen, rather than five COUNT queries
        // that each re-walk the same rows.
        var since = _dateService.CurrentDate.AddDays(-7);
        var rows = await FacilityApplications(facilityId)
            .Select(x => new
            {
                x.Status,
                x.ViewedTimestamp,
                x.CreatedTimestamp,
                x.IsWithdrawn,
                x.IsArchived,
                x.JobId,
            })
            .ToListAsync();

        var live = rows.Where(x => !x.IsArchived && !x.IsWithdrawn).ToList();

        var topJobIds = live
            .GroupBy(x => x.JobId)
            .OrderByDescending(x => x.Count())
            .Take(TopJobsCount)
            .Select(x => new { JobId = x.Key, Count = x.Count(), Unread = x.Count(z => z.ViewedTimestamp is null) })
            .ToList();

        var topJobEntities = await _context.Job
            .AsNoTracking()
            .Where(x => topJobIds.Select(z => z.JobId).Contains(x.Id))
            .Select(x => new { x.Id, x.ReferenceId, x.Title })
            .ToListAsync();

        var recent = await FacilityApplications(facilityId)
            .WithCardIncludes()
            .Where(x => !x.IsArchived)
            .OrderByDescending(x => x.CreatedTimestamp)
            .Take(RecentApplicationsCount)
            .ToListAsync();

        return new FacilityDashboardModel
        {
            FacilityId = facility.Id,
            FacilityName = facility.Name,
            ActiveJobCount = activeJobCount,
            TotalApplicationCount = rows.Count,
            UnreadApplicationCount = live.Count(x => x.ViewedTimestamp is null),
            ApplicationsLast7Days = rows.Count(x => x.CreatedTimestamp >= since),
            UnreadMessageCount = (await _messageService.GetUnreadCount()).Count,
            StatusCounts = AllStatuses
                .Select(status => new ApplicationStatusCountModel
                {
                    Status = status,
                    Count = live.Count(x => x.Status == status),
                })
                .ToList(),
            RecentApplications = recent.Select(x => x.ToListModel()).ToList(),
            TopJobs = topJobIds
                .Select(x =>
                {
                    var job = topJobEntities.First(z => z.Id == x.JobId);
                    return new FacilityJobApplicationCountModel
                    {
                        JobId = job.Id,
                        ReferenceId = job.ReferenceId,
                        Title = job.Title,
                        ApplicationCount = x.Count,
                        UnreadCount = x.Unread,
                    };
                })
                .ToList(),
        };
    }

    public async Task<ListItemsModel<ClinicianApplicationModel>> GetClinicianApplications()
    {
        var clinicianId = _userContextService.UserId;

        var entities = await _context.JobApplication
            .AsNoTracking()
            .WithClinicianIncludes()
            .Where(x => x.ClinicianId == clinicianId)
            .OrderByDescending(x => x.CreatedTimestamp)
            .ToListAsync();

        return entities
            .Select(x => x.ToClinicianModel())
            .ToListModel(new SearchCriteriaModel());
    }

    public async Task<ClinicianDashboardModel> GetClinicianDashboard()
    {
        var clinicianId = _userContextService.UserId;

        var clinician = await _context.Clinician
            .AsNoTracking()
            .WithProfileIncludes()
            .FirstOrDefaultAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        var profile = clinician.ToModel();

        var applications = await _context.JobApplication
            .AsNoTracking()
            .WithClinicianIncludes()
            .Where(x => x.ClinicianId == clinicianId)
            .OrderByDescending(x => x.CreatedTimestamp)
            .ToListAsync();

        var live = applications.Where(x => !x.IsWithdrawn).ToList();

        var savedJobIds = await _context.SavedJob
            .AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId)
            .OrderByDescending(x => x.CreatedTimestamp)
            .Select(x => x.JobId)
            .ToListAsync();

        var recentSaved = await _context.Job
            .AsNoTracking()
            .WithJobIncludes()
            .Where(x => savedJobIds.Take(ClinicianRecentCount).Contains(x.Id) && x.IsActive && !x.IsDeleted)
            .ToListAsync();

        return new ClinicianDashboardModel
        {
            TotalApplications = applications.Count,
            ActiveApplications = live.Count(x => x.Status != JobApplicationStatusConstants.Hired),
            InterviewingCount = live.Count(x => x.Status == JobApplicationStatusConstants.Interviewing),
            OfferCount = live.Count(x => x.Status == JobApplicationStatusConstants.Offer),
            SavedJobCount = savedJobIds.Count,
            UnreadMessageCount = (await _messageService.GetUnreadCount()).Count,
            ProfileCompleteness = profile.ProfileCompleteness,
            ProfileGaps = profile.ProfileGaps,
            StatusCounts = AllStatuses
                .Select(status => new ApplicationStatusCountModel
                {
                    Status = status,
                    Count = live.Count(x => x.Status == status),
                })
                .ToList(),
            RecentApplications = applications
                .Take(ClinicianRecentCount)
                .Select(x => x.ToClinicianModel())
                .ToList(),
            RecommendedJobs = await GetRecommendedJobs(clinician, applications.Select(x => x.JobId).ToList()),
            RecentSavedJobs = recentSaved.Select(x => x.ToListModel()).ToList(),
        };
    }

    /// <summary>
    /// Open jobs matching the clinician's own specialty, excluding anything they have already
    /// applied to. Falls back to the newest jobs when the profile has no specialty yet — a brand
    /// new account should still see a populated screen rather than an apology.
    /// </summary>
    private async Task<List<JobListModel>> GetRecommendedJobs(DbEntity.Clinician clinician, List<Guid> appliedJobIds)
    {
        var query = _context.Job
            .AsNoTracking()
            .WithJobIncludes()
            .Where(x => x.IsActive && !x.IsDeleted && !appliedJobIds.Contains(x.Id));

        if (clinician.SpecialtyId is { } specialtyId)
            query = query.Where(x => x.SpecialtyId == specialtyId);
        else if (clinician.DisciplineId is { } disciplineId)
            query = query.Where(x => x.DisciplineId == disciplineId);

        var jobs = await query
            .OrderByDescending(x => x.StateId == clinician.StateId)
            .ThenByDescending(x => x.PostedDate)
            .Take(ClinicianSuggestionCount)
            .ToListAsync();

        return jobs.Select(x => x.ToListModel()).ToList();
    }

    /// <summary>
    /// Sets <see cref="JobApplicationListModel.LicensePathForJob"/> on every card of a page. The
    /// job's credential and state are not on the card model, so one query reads them for the
    /// page's applications, and <see cref="LicensePathCalculator"/> then answers all of them from
    /// one load of the page's clinicians and their license rows. Paths already worked out for the
    /// compact filter are reused.
    /// </summary>
    private async Task<List<JobApplicationListModel>> AttachLicensePaths(
        IEnumerable<JobApplicationListModel> items, Dictionary<Guid, LicensePathConstants>? knownPaths)
    {
        // Materialized once and handed back, so the page keeps the very objects that were stamped.
        var cards = items.ToList();
        if (cards.Count == 0) return cards;

        var paths = knownPaths;
        if (paths is null)
        {
            var applicationIds = cards.Select(x => x.ApplicationId).ToList();
            var targets = await _context.JobApplication
                .AsNoTracking()
                .Where(x => applicationIds.Contains(x.Id))
                .Select(x => new LicensePathTarget(x.Id, x.ClinicianId, x.Job.DisciplineId, x.Job.StateId))
                .ToListAsync();

            paths = await LicensePathCalculator.Calculate(_context, targets, _dateService.CurrentDate);
        }

        foreach (var card in cards)
            card.LicensePathForJob = paths.TryGetValue(card.ApplicationId, out var path) ? path : null;

        return cards;
    }

    private IQueryable<DbEntity.JobApplication> FacilityApplications(Guid facilityId)
        => _context.JobApplication
            .AsNoTracking()
            .Where(x => x.Job.FacilityId == facilityId);

    private static IQueryable<DbEntity.JobApplication> ApplyFilters(
        IQueryable<DbEntity.JobApplication> source,
        JobApplicationListQueryModel query)
        => source
            .WhereAnyMatch(query.StatusFilter, x => x.Status)
            .WhereNotNull(query.JobFilter, value => x => x.JobId == value)
            .WhereNotNull(query.IsUnread, value => x => (x.ViewedTimestamp == null) == value)
            .WhereNotNull(query.IsWithdrawn, value => x => x.IsWithdrawn == value)
            .WhereNotNull(query.IsArchived, value => x => x.IsArchived == value)
            // WhereContainsCi, never .ToLower() on a column: lower-casing the column defeats its
            // index, and a raw Contains on the ci_collation columns throws 0A000 on PostgreSQL.
            .WhereContainsCi(
                query.Search?.Trim(),
                x => x.Clinician.FirstName,
                x => x.Clinician.LastName,
                x => x.Clinician.Email,
                x => x.Job.Title,
                x => x.Job.ReferenceId);

    private static void EnsureOwnedByFacility(DbEntity.JobApplication entity, Guid facilityId)
    {
        if (entity.Job.FacilityId != facilityId)
            throw new ForbiddenException();
    }

    private Task<bool> HasCurrentResume(Guid clinicianId)
        => _context.ClinicianDocument
            .AsNoTracking()
            .AnyAsync(x => x.ClinicianId == clinicianId
                && x.DocumentType == DocumentTypeConstants.Resume
                && x.IsCurrent);

    private async Task<DbEntity.FacilityUser> GetCallerFacilityUser()
    {
        var facilityUser = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (facilityUser is null)
            throw new ForbiddenException();

        return facilityUser;
    }

    private static readonly FacilityUserRoleConstants[] ApplicationWriteRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
    ];

    /// <summary>
    /// The caller's seat, refused unless it may move or archive applications. Same shape as
    /// <c>JobService.GetCallerJobWriter</c> — <see cref="FacilityUserRoleConstants.Viewer"/> and a
    /// deactivated seat are read-only here for the same reason they are read-only for postings.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerApplicationWriter()
    {
        var facilityUser = await GetCallerFacilityUser();

        if (!facilityUser.IsActive || !ApplicationWriteRoles.Contains(facilityUser.Role))
            throw new ForbiddenException();

        return facilityUser;
    }
}
