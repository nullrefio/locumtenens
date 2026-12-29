using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Services;

public interface IJobTemplateService
{
    [QueryMethod]
    Task<PaginatedResponseModel<JobTemplateListModel>> Get(JobTemplateListQueryModel query);
    [QueryMethod]
    Task<JobTemplateModel> GetTemplate(Guid templateId);
    [CommandMethod]
    Task<JobTemplateModel> Create(CreateJobTemplateModel model);
    [CommandMethod]
    Task<JobTemplateModel> Update(Guid templateId, UpdateJobTemplateModel model);
    [CommandMethod]
    Task Delete(Guid templateId);
    [CommandMethod]
    Task<JobModel> CreateJobFromTemplate(Guid templateId, CreateJobFromTemplateModel overrides);
}

/// <summary>
/// A facility's reusable posting skeletons.
/// </summary>
/// <remarks>
/// <para>
/// Entirely facility-scoped: the facility comes from <c>UserContextService.UserId</c> on every read
/// and write and never from the request, a template belonging to another facility is a
/// <see cref="ForbiddenException"/> rather than a 404, and deleting is soft
/// (<c>JobTemplate.IsDeleted</c>) exactly as a posting's is.
/// </para>
/// <para>
/// <see cref="CreateJobFromTemplate"/> deliberately goes through <see cref="IJobService.Create"/>
/// rather than inserting a <c>DbEntity.Job</c> of its own. The reference id, the geocoding of
/// <c>Zip</c> into a coordinate pair, the publish-or-draft decision and the pay and position rules
/// all live there, and a second copy of them here would be a second copy to get wrong — a posting
/// made from a template has to be indistinguishable from one typed by hand. Nothing links the two
/// rows afterwards, so editing a template never rewrites a posting made from it.
/// </para>
/// </remarks>
[ScopedLifetime]
public class JobTemplateService : ServiceBase, IJobTemplateService
{
    /// <summary>
    /// The seats that may write a template — the same set that may write a posting.
    /// <see cref="FacilityUserRoleConstants.Viewer"/> is read-only, which is the whole of what a
    /// Viewer is for.
    /// </summary>
    private static readonly FacilityUserRoleConstants[] TemplateWriteRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
    ];

    private readonly IJobService _jobService;

    public JobTemplateService(IServiceConfiguration serviceConfiguration, IJobService jobService)
        : base(serviceConfiguration)
    {
        _jobService = jobService.ThrowIfArgumentNull();
    }

    public async Task<PaginatedResponseModel<JobTemplateListModel>> Get(JobTemplateListQueryModel query)
    {
        query.Validate();

        var facilityId = await GetCallerFacilityId();

        var lambda = FacilityTemplates(facilityId)
            .WithTemplateIncludes()
            .WhereAnyMatch(query.DisciplineFilter, x => x.DisciplineId)
            .WhereAnyMatch(query.SpecialtyFilter, x => x.SpecialtyId)
            .WhereAnyMatch(query.JobTypeFilter, x => x.JobTypeId)
            .WhereAnyMatch(query.StateFilter, x => x.StateId)
            // The internal Name is searched alongside the public Title because a recruiter looking
            // for "nights CRNA" is searching their own shelf labels.
            .WhereContainsCi(query.Search?.Trim(), x => x.Name, x => x.Title, x => x.Summary);

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    public async Task<JobTemplateModel> GetTemplate(Guid templateId)
    {
        var facilityId = await GetCallerFacilityId();
        return (await LoadTemplate(templateId, facilityId)).ToModel();
    }

    public async Task<JobTemplateModel> Create(CreateJobTemplateModel model)
    {
        model.Validate();

        var writer = await GetCallerTemplateWriter();

        var entity = new DbEntity.JobTemplate
        {
            FacilityId = writer.FacilityId,
            Name = model.Name,
            Title = model.Title,
            Summary = model.Summary,
            DisciplineId = model.DisciplineId,
            SpecialtyId = model.SpecialtyId,
            JobTypeId = model.JobTypeId,
            StateId = model.StateId,
            City = model.City,
            Zip = model.Zip,
            Setting = model.Setting,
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
            CreatedByFacilityUserId = writer.Id,
            IsDeleted = false,
        };

        _context.JobTemplate.Add(entity);
        await _context.SaveChangesAsync();

        return (await LoadTemplate(entity.Id, writer.FacilityId)).ToModel();
    }

    /// <summary>
    /// A replacement, not a patch. <c>UseCount</c> and <c>LastUsedTimestamp</c> are not in the
    /// write model and are never touched here — they are the row's own history, not something a
    /// client gets to rewrite.
    /// </summary>
    public async Task<JobTemplateModel> Update(Guid templateId, UpdateJobTemplateModel model)
    {
        model.Validate();

        var writer = await GetCallerTemplateWriter();
        var entity = await LoadTemplate(templateId, writer.FacilityId, tracked: true);

        entity.Name = model.Name;
        entity.Title = model.Title;
        entity.Summary = model.Summary;
        entity.DisciplineId = model.DisciplineId;
        entity.SpecialtyId = model.SpecialtyId;
        entity.JobTypeId = model.JobTypeId;
        entity.StateId = model.StateId;
        entity.City = model.City;
        entity.Zip = model.Zip;
        entity.Setting = model.Setting;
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

        await _context.SaveChangesAsync();

        return (await LoadTemplate(templateId, writer.FacilityId)).ToModel();
    }

    /// <summary>
    /// Soft delete, for the same reason a posting's is: the row keeps existing so a job created
    /// from it can still be traced back to where it came from.
    /// </summary>
    public async Task Delete(Guid templateId)
    {
        var writer = await GetCallerTemplateWriter();
        var entity = await LoadTemplate(templateId, writer.FacilityId, tracked: true);

        entity.IsDeleted = true;
        await _context.SaveChangesAsync();
    }

    /// <summary>
    /// Turns a skeleton into a real posting: the template's values, then the caller's overrides,
    /// then straight into <see cref="IJobService.Create"/>.
    /// </summary>
    /// <remarks>
    /// The use counters are stamped <i>after</i> the posting exists, and deliberately so: a request
    /// the job service rejects should not leave a facility's template looking as though it had been
    /// used. <c>JobService.Create</c> saves on the same scoped context, so incrementing first would
    /// flush the counter along with the posting whether or not the posting survived validation.
    /// </remarks>
    public async Task<JobModel> CreateJobFromTemplate(Guid templateId, CreateJobFromTemplateModel overrides)
    {
        var writer = await GetCallerTemplateWriter();
        var template = await LoadTemplate(templateId, writer.FacilityId, tracked: true);

        // Whether the request has to supply a state and a rate depends on whether this template
        // carries them, so the template's values go in before the request validates itself.
        overrides.ApplyTemplateDefaults(template.StateId, template.CompValue);
        overrides.Validate();

        var model = new CreateJobModel
        {
            Title = overrides.Title ?? template.Title,
            Summary = overrides.Summary ?? template.Summary,
            DisciplineId = template.DisciplineId,
            SpecialtyId = template.SpecialtyId,
            JobTypeId = template.JobTypeId,
            StateId = (overrides.StateId ?? template.StateId)!.Value,
            City = overrides.City ?? template.City,
            Zip = overrides.Zip ?? template.Zip,
            Setting = overrides.Setting ?? template.Setting,
            StartDate = overrides.StartDate,
            EndDate = overrides.EndDate,
            // Zero is the honest default for a posting nobody gave a length: permanent placements
            // have no contract length, and the column is not nullable.
            DurationWeeks = overrides.DurationWeeks ?? template.DurationWeeks ?? 0,
            HoursPerWeek = overrides.HoursPerWeek ?? template.HoursPerWeek,
            Shift = overrides.Shift ?? template.Shift,
            Call = overrides.Call ?? template.Call,
            CompUnit = overrides.CompUnit ?? template.CompUnit,
            CompValue = (overrides.CompValue ?? template.CompValue)!.Value,
            CompValueMax = overrides.CompValueMax ?? template.CompValueMax,
            IsTelehealth = overrides.IsTelehealth ?? template.IsTelehealth,
            IsBoardCertificationRequired = overrides.IsBoardCertificationRequired ?? template.IsBoardCertificationRequired,
            Requirements = (template.Requirements ?? []).ToList(),
            Description = (template.Description ?? []).ToList(),
            Highlights = (template.Highlights ?? []).ToList(),
            OpenPositions = overrides.OpenPositions,
            IsFeatured = overrides.IsFeatured,
            IsHot = overrides.IsHot,
            PublishImmediately = overrides.PublishImmediately,
        };

        var job = await _jobService.Create(model);

        template.UseCount++;
        template.LastUsedTimestamp = _dateService.CurrentDate;
        await _context.SaveChangesAsync();

        return job;
    }

    /// <summary>
    /// One template, already proven to belong to the caller's facility. Another facility's template
    /// is a 403 rather than a 404: the caller is authenticated and the row exists, and pretending
    /// otherwise would be a lie the client cannot act on.
    /// </summary>
    private async Task<DbEntity.JobTemplate> LoadTemplate(Guid templateId, Guid facilityId, bool tracked = false)
    {
        var source = _context.JobTemplate.WithTemplateIncludes().Where(x => !x.IsDeleted);
        source = tracked ? source.AsTracking() : source.AsNoTracking();

        var entity = await source
            .FirstOrDefaultAsync(x => x.Id == templateId)
            .ThrowIfNotFoundAsync(nameof(_context.JobTemplate));

        if (entity.FacilityId != facilityId)
            throw new ForbiddenException();

        return entity;
    }

    private IQueryable<DbEntity.JobTemplate> FacilityTemplates(Guid facilityId)
        => _context.JobTemplate.AsNoTracking().Where(x => !x.IsDeleted && x.FacilityId == facilityId);

    /// <summary>
    /// The caller's own seat, resolved from <c>UserContextService.UserId</c> rather than an
    /// argument. A clinician's token, or an id with no row behind it, is a 403 rather than an empty
    /// result.
    /// </summary>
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
    /// The caller's seat, refused unless it may write. A deactivated seat is refused too — a
    /// removed recruiter keeps their name on the rows they created, but not the ability to add
    /// more.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerTemplateWriter()
    {
        var facilityUser = await GetCallerFacilityUser();

        if (!facilityUser.IsActive || !TemplateWriteRoles.Contains(facilityUser.Role))
            throw new ForbiddenException();

        return facilityUser;
    }
}
