using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Location.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;

public interface IJobService
{
    [QueryMethod]
    Task<PaginatedResponseModel<JobListModel>> Get(JobListQueryModel query);
    [QueryMethod]
    Task<PaginatedResponseModel<JobListModel>> GetMine(JobListQueryModel query);
    [QueryMethod("Find")]
    Task<JobModel> Get(Guid jobId);
    [QueryMethod("FindMine")]
    Task<JobModel> GetMine(Guid jobId);
    [QueryMethod]
    Task<JobModel> GetByReferenceId(string referenceId);
    [QueryMethod]
    Task<ListItemsModel<JobListModel>> GetFeatured(int take = 8);
    [QueryMethod]
    Task<ListItemsModel<JobListModel>> GetRelated(Guid jobId, int take = 6);
    [QueryMethod]
    Task<JobFacetsModel> GetFacets();
    [CommandMethod]
    Task RecordView(Guid jobId);
    [CommandMethod]
    Task<JobModel> Create(CreateJobModel model);
    [CommandMethod]
    Task<JobModel> Update(Guid jobId, UpdateJobModel model);
    [CommandMethod]
    Task<JobModel> SetStatus(Guid jobId, JobStatusConstants status);
    [CommandMethod]
    Task<BulkJobStatusResultModel> SetBulkStatus(BulkJobStatusModel model);
    [CommandMethod]
    Task<JobModel> Duplicate(Guid jobId);
    [CommandMethod]
    Task Delete(Guid jobId);
}

/// <summary>
/// Everything that reads or writes a posting.
/// </summary>
/// <remarks>
/// <para>
/// The reads are anonymous — a job board that makes you sign in to look at jobs has no traffic —
/// and the writes are gated on the <c>facility</c> role. On every write the owning facility comes
/// from the caller's bearer token via <see cref="GetCallerFacilityId"/> and never from the request
/// body, and an attempt to touch another facility's posting is a 403 rather than a 404, so the
/// distinction between "does not exist" and "not yours" is never leaked.
/// </para>
/// <para>
/// A posting carries <b>two</b> lifecycles and they are not the same thing.
/// <c>IsActive</c>/<c>IsDeleted</c> are the soft-delete pair every query filters on;
/// <c>Status</c> is the editorial workflow a facility drives. A public read is
/// <c>IsActive &amp;&amp; !IsDeleted &amp;&amp; Status == Published</c> — see
/// <see cref="ActiveJobs"/> — while the owning facility's own board goes through
/// <see cref="FacilityJobs"/> and sees every status except a deleted row.
/// </para>
/// <para>
/// Every write additionally passes <see cref="GetCallerJobWriter"/>, which refuses a deactivated
/// seat and a <see cref="FacilityUserRoleConstants.Viewer"/>. Seat roles are enforced here rather
/// than on the route, because the question is about the row being written and not about the
/// endpoint being called.
/// </para>
/// <para>
/// <see cref="Create"/> and <see cref="Update"/> also resolve <c>Job.Latitude</c>/
/// <c>Job.Longitude</c> on every save — see <see cref="ResolveJobCoordinates"/> — from
/// <c>Job.Zip</c>, falling back to <c>Job.City</c> plus the state's abbreviation, and clearing them
/// to <c>null</c> when neither resolves. There is no request field for either coordinate: a
/// posting's pin is always derived, never entered.
/// </para>
/// </remarks>
[ScopedLifetime]
public class JobService : ServiceBase, IJobService
{
    /// <summary>
    /// The seats that may write a posting. <see cref="FacilityUserRoleConstants.Viewer"/> is
    /// read-only, and the API refusing the write is the rule — a client hiding the button is a
    /// courtesy.
    /// </summary>
    private static readonly FacilityUserRoleConstants[] JobWriteRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
    ];

    private readonly ILocationLookupService _locationLookupService;

    public JobService(IServiceConfiguration serviceConfiguration, ILocationLookupService locationLookupService)
        : base(serviceConfiguration)
    {
        _locationLookupService = locationLookupService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<JobListModel>> Get(JobListQueryModel query)
    {
        query.Validate();
        var lambda = await JobBaseQuery(ActiveJobs(), query);
        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        var page = await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);

        await AttachShortageAreas(page.Items);
        return RefineByRadius(page, query);
    }

    /// <summary>
    /// The facility-scoped counterpart to <see cref="Get"/>: the same filter surface, but the
    /// facility is resolved from the caller's token exactly as the write endpoints do rather than
    /// trusted from the query string. Any client-supplied
    /// <see cref="JobListQueryModel.FacilityFilter"/> is harmless — the source below is already
    /// narrowed to the caller's own facility, so a filter can only narrow it further. Unlike the
    /// public search this sees drafts, paused, filled and closed postings, which is what
    /// <see cref="JobListQueryModel.StatusFilter"/> is for.
    /// </summary>
    public async Task<PaginatedResponseModel<JobListModel>> GetMine(JobListQueryModel query)
    {
        query.Validate();

        var facilityId = await GetCallerFacilityId();
        var lambda = (await JobBaseQuery(FacilityJobs(facilityId), query, facilityView: true))
            .WhereAnyMatch(query.StatusFilter, x => x.Status);
        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        var page = await lambda
            .Mapper(query, x => x.ToListModel(facilityView: true))
            .ApplySort()
            .ToPagedModel(cacher);

        return RefineByRadius(page, query);
    }

    public async Task<JobModel> Get(Guid jobId)
    {
        var entity = await ActiveJobs()
            .WithJobIncludes()
            .FirstOrDefaultAsync(x => x.Id == jobId)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        var model = entity.ToModel();
        model.LicensePathForCaller = await GetLicensePathForCaller(entity);
        await AttachShortageAreas([model]);
        return model;
    }

    /// <summary>
    /// The owning facility's own view of one posting, whatever its status. <see cref="Get"/>
    /// cannot serve the employer's edit screen: a draft it has never published would 404 against a
    /// read that filters on <see cref="JobStatusConstants.Published"/>, which is exactly the
    /// posting the facility is trying to finish.
    /// </summary>
    public async Task<JobModel> GetMine(Guid jobId)
    {
        var facilityId = await GetCallerFacilityId();

        return await FacilityJobs(facilityId)
            .WithFacilityJobIncludes()
            .FirstOrDefaultAsync(x => x.Id == jobId)
            .ThrowIfNotFoundAsync(nameof(_context.Job))
            .ReturnAsync(x => x.ToModel(facilityView: true));
    }

    /// <summary>
    /// The detail page's own lookup. Takes the URL's last segment with or without its <c>job-</c>
    /// prefix, so <c>/…/job-4K9QXTA2</c> and a bare reference id both work.
    /// </summary>
    public async Task<JobModel> GetByReferenceId(string referenceId)
    {
        var normalized = JobReferenceIdGenerator.Normalize(referenceId);

        var entity = await ActiveJobs()
            .WithJobIncludes()
            .FirstOrDefaultAsync(x => x.ReferenceId == normalized)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        var model = entity.ToModel();
        model.LicensePathForCaller = await GetLicensePathForCaller(entity);
        await AttachShortageAreas([model]);
        return model;
    }

    public async Task<ListItemsModel<JobListModel>> GetFeatured(int take = 8)
    {
        var featured = await ActiveJobs()
            .WithJobIncludes()
            .Where(x => x.IsFeatured)
            .OrderByDescending(x => x.PostedDate)
            .ThenByDescending(x => x.ReferenceId)
            .Take(take)
            .Mapper(new SearchCriteriaModel(), x => x.ToListModel())
            .ToListModel(_context);

        await AttachShortageAreas(featured.Items);
        return featured;
    }

    /// <summary>
    /// "More jobs like this" for the detail page: same specialty, same state first, the job itself
    /// excluded.
    /// </summary>
    /// <remarks>
    /// Ordering by <c>StateId == thisState</c> descending puts in-state matches at the top without
    /// a second query or a union — a clinician looking at an Arkansas allergy job cares far more
    /// about the other Arkansas allergy jobs than about the Oregon ones, but an empty panel is
    /// worse than a distant match, so this degrades rather than filters.
    /// </remarks>
    public async Task<ListItemsModel<JobListModel>> GetRelated(Guid jobId, int take = 6)
    {
        var job = await ActiveJobs()
            .FirstOrDefaultAsync(x => x.Id == jobId)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        var related = await ActiveJobs()
            .WithJobIncludes()
            .Where(x => x.Id != job.Id && x.SpecialtyId == job.SpecialtyId)
            .OrderByDescending(x => x.StateId == job.StateId)
            .ThenByDescending(x => x.PostedDate)
            .Take(take)
            .Mapper(new SearchCriteriaModel(), x => x.ToListModel())
            .ToListModel(_context);

        await AttachShortageAreas(related.Items);
        return related;
    }

    /// <summary>
    /// Live job counts on all three taxonomy axes. Three <c>GROUP BY</c>s against the active
    /// catalog, joined in memory against the resolvers' cached lookup rows rather than in SQL —
    /// the taxonomy is a few hundred rows that every request already has resident, and grouping
    /// with an include would drag the whole specialty table through the query plan for nothing.
    /// </summary>
    public async Task<JobFacetsModel> GetFacets()
    {
        var bySpecialty = await ActiveJobs()
            .GroupBy(x => x.SpecialtyId)
            .Select(x => new { Id = x.Key, Count = x.Count() })
            .ToListAsync();

        var byDiscipline = await ActiveJobs()
            .GroupBy(x => x.DisciplineId)
            .Select(x => new { Id = x.Key, Count = x.Count() })
            .ToListAsync();

        var byState = await ActiveJobs()
            .GroupBy(x => x.StateId)
            .Select(x => new { Id = x.Key, Count = x.Count() })
            .ToListAsync();

        var specialtyCounts = bySpecialty.ToDictionary(x => x.Id, x => x.Count);
        var disciplineCounts = byDiscipline.ToDictionary(x => x.Id, x => x.Count);
        var stateCounts = byState.ToDictionary(x => x.Id, x => x.Count);

        return new JobFacetsModel
        {
            TotalJobs = specialtyCounts.Values.Sum(),
            Specialties = _serviceConfiguration.SpecialtyResolver.All
                .Select(x => x.ToFacetModel(specialtyCounts.GetValueOrDefault(x.Id)))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Name)
                .ToList(),
            Disciplines = _serviceConfiguration.DisciplineResolver.All
                .Select(x => x.ToFacetModel(disciplineCounts.GetValueOrDefault(x.Id)))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Name)
                .ToList(),
            States = _serviceConfiguration.StateResolver.All
                .Select(x => x.ToFacetModel(stateCounts.GetValueOrDefault(x.Id)))
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Name)
                .ToList(),
        };
    }

    /// <summary>
    /// Counts one view of a published posting. Deliberately its own call rather than a side effect
    /// of <see cref="Get"/>: the detail read is also what the facility's own preview, the
    /// related-jobs panel and every crawler hit go through, and a view count that includes those is
    /// a number nobody can act on.
    /// </summary>
    /// <remarks>
    /// A missing posting is silently ignored rather than a 404. This is fire-and-forget telemetry
    /// from a page that has already rendered; failing it would put an error in front of a clinician
    /// about something they neither did nor care about.
    /// </remarks>
    public async Task RecordView(Guid jobId)
    {
        var entity = await _context.Job
            .FirstOrDefaultAsync(x => x.Id == jobId && x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published);

        if (entity is null) return;

        entity.ViewCount += 1;
        await _context.SaveChangesAsync();
    }

    public async Task<JobModel> Create(CreateJobModel model)
    {
        model.Validate();

        var writer = await GetCallerJobWriter();
        var coordinates = await ResolveJobCoordinates(model.Zip, model.City, model.StateId);

        var entity = new DbEntity.Job
        {
            ReferenceId = JobReferenceIdGenerator.Generate(),
            Title = model.Title,
            Summary = model.Summary,
            DisciplineId = model.DisciplineId,
            SpecialtyId = model.SpecialtyId,
            JobTypeId = model.JobTypeId,
            StateId = model.StateId,
            City = model.City,
            Zip = model.Zip,
            Latitude = coordinates?.Latitude,
            Longitude = coordinates?.Longitude,
            CountyFips = ZipPlaceIndex.CountyFipsOf(model.Zip),
            FacilityId = writer.FacilityId,
            Setting = model.Setting,
            StartDate = model.StartDate.ToDateTime(),
            EndDate = model.EndDate.ToDateTime(),
            DurationWeeks = model.DurationWeeks,
            HoursPerWeek = model.HoursPerWeek,
            Shift = model.Shift,
            Call = model.Call,
            CompUnit = model.CompUnit,
            CompValue = model.CompValue,
            CompValueMax = model.CompValueMax,
            IsTelehealth = model.IsTelehealth,
            IsBoardCertificationRequired = model.IsBoardCertificationRequired,
            Requirements = model.Requirements,
            Description = model.Description,
            Highlights = model.Highlights,
            PostedDate = _dateService.CurrentDate,
            OpenPositions = model.OpenPositions,
            Status = model.PublishImmediately ? JobStatusConstants.Published : JobStatusConstants.Draft,
            IsFeatured = model.IsFeatured,
            IsHot = model.IsHot,
            IsActive = true,
            IsDeleted = false,
            CreatedByFacilityUserId = writer.Id,
        };

        _context.Job.Add(entity);
        await _context.SaveChangesAsync();

        // A new posting changes every result count the search page shows — but only if it actually
        // went on the board. A draft is invisible to every public query, so invalidating for one
        // would throw away a warm cache for nothing.
        if (entity.Status == JobStatusConstants.Published)
            _serviceConfiguration.InvalidateQueryCountCache();

        return await GetMine(entity.Id);
    }

    public async Task<JobModel> Update(Guid jobId, UpdateJobModel model)
    {
        model.Validate();

        var writer = await GetCallerJobWriter();
        var entity = await LoadOwned(jobId, writer.FacilityId);
        var coordinates = await ResolveJobCoordinates(model.Zip, model.City, model.StateId);

        entity.Title = model.Title;
        entity.Summary = model.Summary;
        entity.DisciplineId = model.DisciplineId;
        entity.SpecialtyId = model.SpecialtyId;
        entity.JobTypeId = model.JobTypeId;
        entity.StateId = model.StateId;
        entity.City = model.City;
        entity.Zip = model.Zip;
        entity.Latitude = coordinates?.Latitude;
        entity.Longitude = coordinates?.Longitude;
        entity.CountyFips = ZipPlaceIndex.CountyFipsOf(model.Zip);
        entity.Setting = model.Setting;
        entity.StartDate = model.StartDate.ToDateTime();
        entity.EndDate = model.EndDate.ToDateTime();
        entity.DurationWeeks = model.DurationWeeks;
        entity.HoursPerWeek = model.HoursPerWeek;
        entity.Shift = model.Shift;
        entity.Call = model.Call;
        entity.CompUnit = model.CompUnit;
        entity.CompValue = model.CompValue;
        entity.CompValueMax = model.CompValueMax;
        entity.IsTelehealth = model.IsTelehealth;
        entity.IsBoardCertificationRequired = model.IsBoardCertificationRequired;
        entity.Requirements = model.Requirements;
        entity.Description = model.Description;
        entity.Highlights = model.Highlights;
        entity.OpenPositions = model.OpenPositions;
        entity.IsFeatured = model.IsFeatured;
        entity.IsHot = model.IsHot;

        await _context.SaveChangesAsync();
        _serviceConfiguration.InvalidateQueryCountCache();

        return await GetMine(jobId);
    }

    /// <summary>
    /// Moves a posting through the publishing workflow. Every transition is legal except the ones
    /// <see cref="GuardStatusTransition"/> refuses, because a facility that wants to un-close a job
    /// it closed by mistake should not have to recreate it and lose its reference id — which is
    /// pasted into emails and indexed by search engines.
    /// </summary>
    public async Task<JobModel> SetStatus(Guid jobId, JobStatusConstants status)
    {
        var writer = await GetCallerJobWriter();
        var entity = await LoadOwned(jobId, writer.FacilityId);

        GuardStatusTransition(entity, status);
        ApplyStatus(entity, status);

        await _context.SaveChangesAsync();
        _serviceConfiguration.InvalidateQueryCountCache();

        return await GetMine(jobId);
    }

    /// <summary>
    /// The board's "select all, pause" action. Postings that are not the caller's, are deleted, or
    /// are already at the requested status are skipped rather than failing the request — see
    /// <see cref="BulkJobStatusResultModel"/> for why the result says which.
    /// </summary>
    public async Task<BulkJobStatusResultModel> SetBulkStatus(BulkJobStatusModel model)
    {
        model.Validate();

        var writer = await GetCallerJobWriter();

        var entities = await _context.Job
            .Where(x => model.JobIds.Contains(x.Id) && x.FacilityId == writer.FacilityId && !x.IsDeleted)
            .ToListAsync();

        var changed = new List<Guid>();
        foreach (var entity in entities)
        {
            if (entity.Status == model.Status) continue;
            if (!IsTransitionAllowed(entity, model.Status)) continue;

            ApplyStatus(entity, model.Status);
            changed.Add(entity.Id);
        }

        if (changed.Count > 0)
        {
            await _context.SaveChangesAsync();
            _serviceConfiguration.InvalidateQueryCountCache();
        }

        return new BulkJobStatusResultModel
        {
            Requested = model.JobIds.Count,
            Changed = changed.Count,
            SkippedJobIds = model.JobIds.Except(changed).ToList(),
        };
    }

    /// <summary>
    /// Copies a posting into a fresh draft. This is the other half of "we run this assignment every
    /// spring": a <c>JobTemplate</c> is the right answer when a facility knows in advance that it
    /// will repeat, and duplication is the right answer when it turns out afterwards that it did.
    /// </summary>
    /// <remarks>
    /// The copy gets its own reference id and starts as a <see cref="JobStatusConstants.Draft"/>
    /// with no applications, no views and no filled date. It keeps the original's coordinates
    /// rather than re-geocoding — the address has not changed, and a geocoder that happens to be
    /// down should not quietly unpin the copy.
    /// </remarks>
    public async Task<JobModel> Duplicate(Guid jobId)
    {
        var writer = await GetCallerJobWriter();
        var source = await LoadOwned(jobId, writer.FacilityId);

        var entity = new DbEntity.Job
        {
            ReferenceId = JobReferenceIdGenerator.Generate(),
            Title = source.Title,
            Summary = source.Summary,
            DisciplineId = source.DisciplineId,
            SpecialtyId = source.SpecialtyId,
            JobTypeId = source.JobTypeId,
            StateId = source.StateId,
            City = source.City,
            Zip = source.Zip,
            Latitude = source.Latitude,
            Longitude = source.Longitude,
            CountyFips = source.CountyFips,
            FacilityId = source.FacilityId,
            Setting = source.Setting,
            StartDate = source.StartDate,
            EndDate = source.EndDate,
            DurationWeeks = source.DurationWeeks,
            HoursPerWeek = source.HoursPerWeek,
            Shift = source.Shift,
            Call = source.Call,
            CompUnit = source.CompUnit,
            CompValue = source.CompValue,
            CompValueMax = source.CompValueMax,
            IsTelehealth = source.IsTelehealth,
            IsBoardCertificationRequired = source.IsBoardCertificationRequired,
            Requirements = source.Requirements,
            Description = source.Description,
            Highlights = source.Highlights,
            PostedDate = _dateService.CurrentDate,
            OpenPositions = source.OpenPositions,
            Status = JobStatusConstants.Draft,
            IsFeatured = false,
            IsHot = source.IsHot,
            IsActive = true,
            IsDeleted = false,
            CreatedByFacilityUserId = writer.Id,
        };

        _context.Job.Add(entity);
        await _context.SaveChangesAsync();

        return await GetMine(entity.Id);
    }

    /// <summary>
    /// Soft delete. Applications already made against the posting keep pointing at a row that still
    /// exists, so a clinician's application history does not develop holes when a facility takes a
    /// job down.
    /// </summary>
    public async Task Delete(Guid jobId)
    {
        var writer = await GetCallerJobWriter();
        var entity = await LoadOwned(jobId, writer.FacilityId);

        entity.IsActive = false;
        entity.IsDeleted = true;
        await _context.SaveChangesAsync();
        _serviceConfiguration.InvalidateQueryCountCache();
    }

    /// <summary>
    /// The facility the caller writes on behalf of, resolved from <c>UserContextService.UserId</c>
    /// rather than an argument. A caller that is not a facility user — a clinician, or an id with
    /// no row — gets a 403 rather than an empty result.
    /// </summary>
    /// <summary>
    /// The License Planner's answer for the calling clinician and this posting's state and
    /// credential; null for an anonymous caller or one that is not a clinician. Called from the
    /// two public detail reads only, never from a list read, so a search page of 25 cards costs
    /// no planner queries. It reuses <see cref="LicensePathCalculator"/> (and through it the pure
    /// engine) rather than calling <c>ILicensePlannerService</c>, which would evaluate all 60
    /// states to read one.
    /// </summary>
    private async Task<LicensePathConstants?> GetLicensePathForCaller(DbEntity.Job job)
    {
        var callerId = _userContextService.UserId;
        if (callerId == Guid.Empty) return null;

        var paths = await LicensePathCalculator.Calculate(
            _context,
            [new LicensePathTarget(job.Id, callerId, job.DisciplineId, job.StateId)],
            _dateService.CurrentDate);

        return paths.TryGetValue(job.Id, out var path) ? path : null;
    }

    private async Task<Guid> GetCallerFacilityId()
        => (await GetCallerSeat()).FacilityId;

    /// <summary>
    /// The caller's seat, refused unless it may write postings. A deactivated seat is refused for
    /// the same reason a <see cref="FacilityUserRoleConstants.Viewer"/> is: deactivation is how a
    /// seat is removed on this platform, so a token minted before it happened must stop working.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerJobWriter()
    {
        var seat = await GetCallerSeat();

        if (!seat.IsActive || !JobWriteRoles.Contains(seat.Role))
            throw new ForbiddenException();

        return seat;
    }

    private async Task<DbEntity.FacilityUser> GetCallerSeat()
    {
        var callerUserId = _userContextService.UserId;

        var facilityUser = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == callerUserId);

        if (facilityUser is null)
            throw new ForbiddenException();

        return facilityUser;
    }

    /// <summary>
    /// Loads a posting the caller's facility owns, for writing. Another facility's posting is a 403
    /// and not a 404 — the id came from somewhere, so pretending it does not exist tells the caller
    /// less than the truth without hiding anything they did not already know.
    /// </summary>
    private async Task<DbEntity.Job> LoadOwned(Guid jobId, Guid facilityId)
    {
        var entity = await _context.Job
            .FirstOrDefaultAsync(x => x.Id == jobId && !x.IsDeleted)
            .ThrowIfNotFoundAsync(nameof(_context.Job));

        if (entity.FacilityId != facilityId)
            throw new ForbiddenException();

        return entity;
    }

    /// <summary>
    /// A posting's coordinates, resolved every time it is created or updated and never taken from
    /// the request. <c>Zip</c> is tried first, because a ZIP pins a spot far more precisely than a
    /// city name; "<paramref name="city"/>, &lt;state abbreviation&gt;" is tried next when there is
    /// no ZIP or it does not resolve; and <c>null</c> — clearing whatever the posting already had —
    /// when neither does.
    /// </summary>
    /// <remarks>
    /// Clearing rather than keeping a previous value is the deliberate choice. A posting that has
    /// been moved to a city the geocoder does not recognize should drop out of every radius search
    /// rather than keep claiming to be where it used to be, and a posting with no coordinates is
    /// visibly absent from a map in a way a wrong pin is not.
    /// </remarks>
    private async Task<(double Latitude, double Longitude)?> ResolveJobCoordinates(string? zip, string? city, Guid stateId)
    {
        if (!string.IsNullOrWhiteSpace(zip))
        {
            var byZip = await _locationLookupService.ResolveCoordinates(zip.Trim());
            if (byZip is not null) return byZip;
        }

        if (!string.IsNullOrWhiteSpace(city))
        {
            var stateAbbr = _serviceConfiguration.StateResolver.Resolve(stateId)?.Abbr;
            if (!string.IsNullOrWhiteSpace(stateAbbr))
            {
                var byCityState = await _locationLookupService.ResolveCoordinates($"{city.Trim()}, {stateAbbr}");
                if (byCityState is not null) return byCityState;
            }
        }

        return null;
    }

    /// <summary>
    /// Turns the search page's free-text city box into a proper mile-radius search. The
    /// ZIP-vs-"city, state"-vs-partial-text decision is the GeoLocation ApiGateway's, not this
    /// method's — it already makes exactly that decision for its own endpoints, and duplicating it
    /// here would be two parsers to keep in step.
    /// </summary>
    /// <remarks>
    /// A caller that supplied coordinates outright is left alone: direct coordinates always win. A
    /// <see cref="JobListQueryModel.City"/> that fails to geocode — a typo, or the geocoder being
    /// unreachable — is left as plain text, so the existing substring match in
    /// <see cref="JobBaseQuery"/> is the fallback rather than a hard failure. A city that
    /// <i>does</i> resolve clears <see cref="JobListQueryModel.City"/> so the two filters never both
    /// apply: someone searching "Springfield, IL" wants jobs near that point, not only jobs whose
    /// city column happens to contain that text.
    /// </remarks>
    private async Task ResolveCityToRadius(JobListQueryModel query)
    {
        if (query.Latitude is not null && query.Longitude is not null) return;
        if (string.IsNullOrWhiteSpace(query.City)) return;

        var coordinates = await _locationLookupService.ResolveCoordinates(query.City);
        if (coordinates is not { } location) return;

        query.Latitude = location.Latitude;
        query.Longitude = location.Longitude;
        query.RadiusMiles ??= JobListQueryModel.DefaultCityRadiusMiles;
        query.City = null;
    }

    /// <summary>
    /// Fills the county name and the primary care shortage-area fields on a page of results with one query for the
    /// counties on it. The posting's county is stored on the job; what HRSA says about it is joined here so the badge
    /// always reflects the table as loaded.
    /// </summary>
    private async Task AttachShortageAreas(IEnumerable<JobListModel> items)
    {
        var jobs = items.Where(x => x.CountyFips is not null).ToList();
        if (jobs.Count == 0) return;

        var fips = jobs.Select(x => x.CountyFips!).Distinct().ToList();
        var names = (await _context.CountyProfile.AsNoTracking()
                .Where(x => fips.Contains(x.CountyFips))
                .Select(x => new { x.CountyFips, x.Name })
                .ToListAsync())
            .ToDictionary(x => x.CountyFips, x => x.Name);
        var shortages = (await _context.ShortageAreaCounty.AsNoTracking()
                .Where(x => x.Discipline == ShortageDisciplineConstants.Primary && fips.Contains(x.CountyFips))
                .ToListAsync())
            .ToDictionary(x => x.CountyFips);

        foreach (var job in jobs)
        {
            job.CountyName = names.GetValueOrDefault(job.CountyFips!);
            // Only a geographic designation counts: a population-group or facility one says a site or a group is
            // underserved, and nearly every county has one.
            if (!shortages.TryGetValue(job.CountyFips!, out var row) || !row.HasGeographic) continue;
            job.InPrimaryCareShortageArea = true;
            job.PrimaryCareShortageScore = row.GeographicMaxScore;
            job.PrimaryCareShortageCoverage = row.GeographicCoverage;
        }
    }

    /// <summary>Every public read: on the board, not deleted, and published.</summary>
    private IQueryable<DbEntity.Job> ActiveJobs()
        => _context.Job.AsNoTracking()
            .Where(x => x.IsActive && !x.IsDeleted && x.Status == JobStatusConstants.Published);

    /// <summary>The owning facility's own board: every status except a deleted row.</summary>
    private IQueryable<DbEntity.Job> FacilityJobs(Guid facilityId)
        => _context.Job.AsNoTracking().Where(x => !x.IsDeleted && x.FacilityId == facilityId);

    private async Task<IQueryable<DbEntity.Job>> JobBaseQuery(IQueryable<DbEntity.Job> source, JobListQueryModel query, bool facilityView = false)
    {
        source = (facilityView ? source.WithFacilityJobIncludes() : source.WithJobIncludes())
            .WhereAnyMatch(query.DisciplineFilter, x => x.DisciplineId)
            .WhereAnyMatch(query.SpecialtyFilter, x => x.SpecialtyId)
            .WhereAnyMatch(query.StateFilter, x => x.StateId)
            .WhereAnyMatch(query.RegionFilter, x => x.State.RegionId)
            .WhereAnyMatch(query.JobTypeFilter, x => x.JobTypeId)
            .WhereAnyMatch(query.FacilityFilter, x => x.FacilityId)
            .WhereContainsCi(query.Search?.Trim(), x => x.Title, x => x.Summary, x => x.ReferenceId, x => x.City)
            .WhereNotNullGreaterThanOrEqual(query.CompValueMin, x => x.CompValue)
            .WhereNotNullLessThanOrEqual(query.CompValueMax, x => x.CompValue)
            .WhereNotNull(query.CompUnitFilter, value => x => x.CompUnit == value)
            .WhereNotNullGreaterThanOrEqual(query.DurationWeeksMin, x => x.DurationWeeks)
            .WhereNotNullLessThanOrEqual(query.DurationWeeksMax, x => x.DurationWeeks)
            .WhereNotNullGreaterThanOrEqual(query.StartDateFrom.ToDateTime(), x => x.StartDate)
            .WhereNotNullLessThanOrEqual(query.StartDateTo.ToDateTime(), x => x.StartDate)
            // EndDate is nullable — an open-ended assignment has none. The DbExtensions range
            // helpers are only proven against non-nullable selectors in this repo, and the
            // intended semantics here are "must have an end date inside this window", so an
            // open-ended job correctly matches neither bound.
            .WhereNotNull(query.EndDateFrom.ToDateTime(), value => x => x.EndDate != null && x.EndDate >= value)
            .WhereNotNull(query.EndDateTo.ToDateTime(), value => x => x.EndDate != null && x.EndDate <= value)
            .WhereNotNullGreaterThanOrEqual(query.PostedDateFrom.ToDateTime(), x => x.PostedDate)
            .WhereNotNullLessThanOrEqual(query.PostedDateTo.ToDateTime(), x => x.PostedDate)
            .WhereNotNull(query.IsFeatured, value => x => x.IsFeatured == value)
            .WhereNotNull(query.IsHot, value => x => x.IsHot == value)
            .WhereNotNull(query.IsTelehealth, value => x => x.IsTelehealth == value);

        // "Shortage area": only a true filters, and only postings whose county has a live geographic primary care designation (whole or partial).
        if (query.ShortageArea == true)
        {
            source = source.Where(x => x.CountyFips != null
                && _context.ShortageAreaCounty.Any(s => s.CountyFips == x.CountyFips && s.Discipline == ShortageDisciplineConstants.Primary && s.HasGeographic));
        }

        source = await ApplyRadiusFilter(source, query);

        // Applied after the radius, because ResolveCityToRadius clears City when it managed to
        // geocode it — the two filters are alternatives, never both.
        return source.WhereContainsCi(query.City?.Trim(), x => x.City);
    }

    /// <summary>
    /// The mile-radius facet. If the caller only gave a <see cref="JobListQueryModel.City"/> it is
    /// resolved to a coordinate first, and then the exact haversine is pushed into SQL through
    /// <see cref="DataContext.CalcDistance"/> — the same calculation
    /// <c>C:\code\Nullref.GeoLocation</c> uses for its own radius search — so the filter is exact
    /// and <c>TotalItems</c> and pagination are correct.
    /// </summary>
    private async Task<IQueryable<DbEntity.Job>> ApplyRadiusFilter(IQueryable<DbEntity.Job> source, JobListQueryModel query)
    {
        await ResolveCityToRadius(query);

        if (!query.HasRadius) return source;

        var latitude = query.Latitude!.Value;
        var longitude = query.Longitude!.Value;
        var radiusMiles = query.RadiusMiles!.Value;

        return source.Where(x =>
            x.Latitude != null && x.Longitude != null
            && DataContext.CalcDistance(latitude, longitude, x.Latitude.Value, x.Longitude.Value) <= radiusMiles);
    }

    /// <summary>
    /// Drops the corners of the bounding box that lie outside the circle. A no-op against
    /// PostgreSQL — <see cref="ApplyRadiusFilter"/> already filtered exactly there — kept as the
    /// belt to that SQL filter's suspenders rather than as a fallback for it.
    /// </summary>
    private static PaginatedResponseModel<JobListModel> RefineByRadius(
        PaginatedResponseModel<JobListModel> page, JobListQueryModel query)
    {
        if (!query.HasRadius) return page;

        var latitude = query.Latitude!.Value;
        var longitude = query.Longitude!.Value;
        var radiusMiles = query.RadiusMiles!.Value;

        page.Items = page.Items
            .Where(x => GeoDistance.IsWithin(x.Latitude, x.Longitude, latitude, longitude, radiusMiles))
            .ToList();

        return page;
    }

    /// <summary>
    /// The one transition that is genuinely wrong rather than merely unusual: publishing a posting
    /// whose assignment has already ended. Everything else — reopening a closed job, un-filling one
    /// filled in error — is a facility correcting itself, and refusing those would push people into
    /// recreating postings and losing reference ids that are already in inboxes.
    /// </summary>
    private void GuardStatusTransition(DbEntity.Job entity, JobStatusConstants status)
    {
        if (!IsTransitionAllowed(entity, status))
        {
            ModelErrorCollection.ThrowError("This posting's assignment has already ended, so it cannot go back on the board. Duplicate it and set new dates instead.");
        }
    }

    private bool IsTransitionAllowed(DbEntity.Job entity, JobStatusConstants status)
        => status != JobStatusConstants.Published
            || entity.EndDate is null
            || entity.EndDate >= _dateService.CurrentDate.Date;

    /// <summary>
    /// Applies a status and the two stamps that hang off it. <c>FilledDate</c> is set once and
    /// never overwritten — with <c>PostedDate</c> it is the whole of the time-to-fill metric, and a
    /// posting briefly re-opened and re-filled should keep the date it first filled rather than
    /// reporting a fill time of two days.
    /// </summary>
    private void ApplyStatus(DbEntity.Job entity, JobStatusConstants status)
    {
        entity.Status = status;

        if (status == JobStatusConstants.Filled)
            entity.FilledDate ??= _dateService.CurrentDate;

        // Re-posting resets the clock: a posting that goes back on the board after being closed is
        // advertising again, and dating it from months ago would bury it and lie about its age.
        if (status == JobStatusConstants.Published && entity.PostedDate == default)
            entity.PostedDate = _dateService.CurrentDate;
    }
}
