using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Services;

public interface IFacilityService
{
    [QueryMethod]
    Task<FacilityModel> Get(Guid facilityId);
    [QueryMethod]
    Task<FacilityModel> GetBySlug(string slug);
    [QueryMethod]
    Task<FacilityModel> GetOwn();
    [CommandMethod]
    Task<FacilityModel> UpdateOwn(UpdateFacilityModel model);
}

/// <summary>
/// Reads are anonymous — a facility page is a public landing page with the organization's open
/// jobs on it. The single write is scoped to the caller's own facility, resolved from the bearer
/// token.
/// </summary>
/// <remarks>
/// The the sister platform platform this is modeled on exposes create, update and hard-delete on
/// facilities behind a bare <c>[Authorize]</c> with no role and no caller check, which means any
/// signed-in user — including a clinician — can rewrite or delete any facility. That is a real
/// hole and it is not reproduced here: there is no create endpoint (a facility is born with its
/// first user), no delete endpoint at all, and the update resolves the facility from the token
/// rather than accepting an id.
/// </remarks>
[ScopedLifetime]
public class FacilityService : ServiceBase, IFacilityService
{
    public FacilityService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<FacilityModel> Get(Guid facilityId)
    {
        var entity = await _context.Facility
            .AsNoTracking()
            .Include(x => x.State)
            .FirstOrDefaultAsync(x => x.Id == facilityId && x.IsActive)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        return entity.ToModel(await CountOpenJobs(entity.Id));
    }

    public async Task<FacilityModel> GetBySlug(string slug)
    {
        var entity = await _context.Facility
            .AsNoTracking()
            .Include(x => x.State)
            .FirstOrDefaultAsync(x => x.Slug == slug && x.IsActive)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        return entity.ToModel(await CountOpenJobs(entity.Id));
    }

    public async Task<FacilityModel> GetOwn()
        => await Get(await GetCallerFacilityId());

    public async Task<FacilityModel> UpdateOwn(UpdateFacilityModel model)
    {
        model.Validate();

        var facilityId = (await GetCallerFacilityWriter()).FacilityId;

        var entity = await _context.Facility
            .FirstOrDefaultAsync(x => x.Id == facilityId)
            .ThrowIfNotFoundAsync(nameof(_context.Facility));

        entity.Name = model.Name;
        entity.City = model.City;
        entity.StateId = model.StateId;
        entity.Setting = model.Setting;
        entity.WebsiteUrl = model.WebsiteUrl;
        entity.Phone = model.Phone;
        entity.BedCount = model.BedCount;
        entity.About = model.About;

        // The slug is not rewritten on rename. It is a public URL that search engines and saved
        // links already point at; a facility correcting a typo in its name should not 404 every
        // inbound link it has.
        await _context.SaveChangesAsync();

        return await Get(facilityId);
    }

    private Task<int> CountOpenJobs(Guid facilityId)
        => _context.Job
            .AsNoTracking()
            .CountAsync(x => x.FacilityId == facilityId && x.IsActive && !x.IsDeleted);

    private async Task<Guid> GetCallerFacilityId()
    {
        var facilityUser = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (facilityUser is null)
            throw new ForbiddenException();

        return facilityUser.FacilityId;
    }

    private static readonly FacilityUserRoleConstants[] FacilityWriteRoles =
    [
        FacilityUserRoleConstants.Admin,
        FacilityUserRoleConstants.Recruiter,
        FacilityUserRoleConstants.HiringManager,
    ];

    /// <summary>
    /// The caller's seat, refused unless it may edit the facility profile. Same shape as
    /// <c>JobService.GetCallerJobWriter</c> — a <see cref="FacilityUserRoleConstants.Viewer"/> and a
    /// deactivated seat are read-only here for the same reason they are read-only for postings.
    /// </summary>
    private async Task<DbEntity.FacilityUser> GetCallerFacilityWriter()
    {
        var facilityUser = await _context.FacilityUser
            .AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == _userContextService.UserId);

        if (facilityUser is null)
            throw new ForbiddenException();

        if (!facilityUser.IsActive || !FacilityWriteRoles.Contains(facilityUser.Role))
            throw new ForbiddenException();

        return facilityUser;
    }
}
