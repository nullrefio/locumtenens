using Nullref.Common.ModelBases.Exceptions;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.LicensePlanner.Services;

public interface ILicensePlannerService
{
    /// <summary>Anonymous: evaluates the supplied credential and licenses. Nothing is stored.</summary>
    [QueryMethod]
    Task<LicensePlanResultModel> Evaluate(LicensePlanQueryModel model);

    /// <summary>The calling clinician's own plan, from their license rows and home state.</summary>
    [QueryMethod]
    Task<LicensePlanResultModel> GetMine(string? disciplineSlug);

    [QueryMethod]
    Task<ListItemsModel<LicensureCompactModel>> GetCompacts(string? disciplineSlug);

    [QueryMethod]
    Task<StateLicensingRequirementModel> GetRequirement(string disciplineSlug, string stateSlug);
}

/// <summary>
/// The License Planner. All reference data is curated and seeded (compacts, members, board
/// requirements); the rules live in <see cref="LicensePlannerEngine"/>, which takes no
/// <c>DbContext</c>. This class only loads rows and maps results.
/// </summary>
/// <remarks>
/// The planner reads the licenses a clinician has entered. It never claims one is verified; that
/// is <c>ClinicianStateLicense.Status</c>, which this service does not touch.
/// </remarks>
[ScopedLifetime]
public class LicensePlannerService : ServiceBase, ILicensePlannerService
{
    public LicensePlannerService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<LicensePlanResultModel> Evaluate(LicensePlanQueryModel model)
    {
        var discipline = await LoadDiscipline(model.DisciplineSlug);
        var states = await _context.State.AsNoTracking().ToListAsync();

        var abbrs = model.HeldStateAbbrs
            .Select(x => x.Trim().ToUpperInvariant())
            .ToHashSet();
        var held = states
            .Where(x => abbrs.Contains(x.Abbr.ToUpperInvariant()))
            .Select(x => new PlannerHeldLicense(x.Id, discipline.Id, true, null))
            .ToList();

        var home = string.IsNullOrWhiteSpace(model.HomeStateAbbr)
            ? null
            : states.FirstOrDefault(x => string.Equals(x.Abbr, model.HomeStateAbbr.Trim(), StringComparison.OrdinalIgnoreCase));

        return await Build(discipline, states, held, home);
    }

    public async Task<LicensePlanResultModel> GetMine(string? disciplineSlug)
    {
        var clinicianId = UserContextService.UserId;
        var clinician = await _context.Clinician.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Id == clinicianId)
            .ThrowIfNotFoundAsync(nameof(_context.Clinician));

        var discipline = !string.IsNullOrWhiteSpace(disciplineSlug)
            ? await LoadDiscipline(disciplineSlug)
            : clinician.DisciplineId is { } disciplineId
                ? await _context.Discipline.AsNoTracking().FirstAsync(x => x.Id == disciplineId)
                : throw new RequestValidationException(nameof(disciplineSlug), "Choose a credential to plan for.");

        var states = await _context.State.AsNoTracking().ToListAsync();

        var rows = await _context.ClinicianStateLicense.AsNoTracking()
            .Where(x => x.ClinicianId == clinicianId && x.StateId != null)
            .ToListAsync();
        var held = rows
            .Select(x => new PlannerHeldLicense(x.StateId!.Value, x.DisciplineId, x.IsActive, x.ExpireDate))
            .ToList();

        // Until a clinician has entered license rows, fall back to the abbreviations on the profile.
        if (held.Count == 0 && clinician.LicensedStateAbbrs is { Count: > 0 } abbrs)
        {
            var set = abbrs.Select(x => x.ToUpperInvariant()).ToHashSet();
            held = states
                .Where(x => set.Contains(x.Abbr.ToUpperInvariant()))
                .Select(x => new PlannerHeldLicense(x.Id, discipline.Id, true, null))
                .ToList();
        }

        var home = clinician.StateId is { } homeId ? states.FirstOrDefault(x => x.Id == homeId) : null;

        return await Build(discipline, states, held, home);
    }

    public async Task<ListItemsModel<LicensureCompactModel>> GetCompacts(string? disciplineSlug)
    {
        var query = _context.LicensureCompact.AsNoTracking()
            .Include(x => x.MemberList).ThenInclude(x => x.State)
            .Include(x => x.DisciplineList).ThenInclude(x => x.Discipline)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(disciplineSlug))
        {
            var slug = disciplineSlug.Trim();
            query = query.Where(x => x.DisciplineList.Any(d => d.Discipline.Slug == slug));
        }

        var items = await query.OrderBy(x => x.Name).ToListAsync();

        return items
            .Select(x => x.ToModel(x.DisciplineList.Select(d => d.Discipline.Slug).OrderBy(s => s).ToList()))
            .ToListModel(new SearchCriteriaModel());
    }

    public async Task<StateLicensingRequirementModel> GetRequirement(string disciplineSlug, string stateSlug)
    {
        var discipline = await LoadDiscipline(disciplineSlug);
        var slug = stateSlug.Trim();
        var state = await _context.State.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Slug == slug)
            .ThrowIfNotFoundAsync(nameof(_context.State));

        var requirement = await _context.StateLicensingRequirement.AsNoTracking()
            .FirstOrDefaultAsync(x => x.StateId == state.Id && x.DisciplineId == discipline.Id)
            .ThrowIfNotFoundAsync(nameof(_context.StateLicensingRequirement));

        var model = requirement.ToModel();

        var compacts = await _context.LicensureCompact.AsNoTracking()
            .Include(x => x.MemberList).ThenInclude(x => x.State)
            .Include(x => x.DisciplineList).ThenInclude(x => x.Discipline)
            .Where(x => x.DisciplineList.Any(d => d.DisciplineId == discipline.Id)
                && x.MemberList.Any(m => m.StateId == state.Id))
            .OrderBy(x => x.Name)
            .ToListAsync();

        model.CompactRoutes = compacts
            .Select(x => x.ToModel(x.DisciplineList.Select(d => d.Discipline.Slug).OrderBy(s => s).ToList()))
            .ToList();

        return model;
    }

    private async Task<DbEntity.Discipline> LoadDiscipline(string slug)
    {
        var trimmed = slug.Trim();
        return await _context.Discipline.AsNoTracking()
            .FirstOrDefaultAsync(x => x.Slug == trimmed)
            .ThrowIfNotFoundAsync(nameof(_context.Discipline));
    }

    private async Task<LicensePlanResultModel> Build(
        DbEntity.Discipline discipline, List<DbEntity.State> states,
        IReadOnlyCollection<PlannerHeldLicense> held, DbEntity.State? home)
    {
        var compacts = await _context.LicensureCompact.AsNoTracking()
            .Include(x => x.MemberList)
            .Where(x => x.DisciplineList.Any(d => d.DisciplineId == discipline.Id))
            .ToListAsync();

        var requirements = await _context.StateLicensingRequirement.AsNoTracking()
            .Where(x => x.DisciplineId == discipline.Id)
            .ToListAsync();

        var results = LicensePlannerEngine.Evaluate(
            discipline.Id,
            held,
            home?.Id,
            states.Select(x => x.ToPlanner()).ToList(),
            compacts.Select(x => x.ToPlanner()).ToList(),
            requirements.Select(x => x.ToPlanner()).ToList(),
            _dateService.CurrentDate);

        return new LicensePlanResultModel
        {
            DisciplineSlug = discipline.Slug,
            DisciplineName = discipline.Name,
            HomeStateAbbr = home?.Abbr,
            Results = results.Select(x => x.ToModel()).ToList(),
        };
    }
}
