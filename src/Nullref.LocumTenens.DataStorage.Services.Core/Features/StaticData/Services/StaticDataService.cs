using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Services;

public interface IStaticDataService
{
    [QueryMethod]
    Task<ListItemsModel<DisciplineModel>> GetDisciplines();
    [QueryMethod]
    Task<ListItemsModel<SpecialtyModel>> GetSpecialties();
    [QueryMethod]
    Task<ListItemsModel<StateModel>> GetStates();
    [QueryMethod]
    Task<ListItemsModel<RegionModel>> GetRegions();
    [QueryMethod]
    Task<ListItemsModel<JobTypeModel>> GetJobTypes();
}

/// <summary>
/// The taxonomy the whole site is built on: 34 disciplines, 257 specialties, 60 locations, 6
/// regions and 3 job types, all seeded from LocumTenens's own filter dropdowns.
/// </summary>
/// <remarks>
/// These five lists are fetched once per page load by the website and cached there for the
/// session, which is why they are returned whole rather than paged — a partial specialty list
/// would leave filter dropdowns silently missing options.
/// </remarks>
[ScopedLifetime]
public class StaticDataService : ServiceBase, IStaticDataService
{
    public StaticDataService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<ListItemsModel<DisciplineModel>> GetDisciplines()
    {
        return await _context.Discipline
            .AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .Mapper(new SearchCriteriaModel(), x => x.ToModel())
            .ToListModel(_context);
    }

    public async Task<ListItemsModel<SpecialtyModel>> GetSpecialties()
    {
        return await _context.Specialty
            .AsNoTracking()
            .Include(x => x.Discipline)
            .OrderBy(x => x.Name)
            .Mapper(new SearchCriteriaModel(), x => x.ToModel())
            .ToListModel(_context);
    }

    public async Task<ListItemsModel<StateModel>> GetStates()
    {
        return await _context.State
            .AsNoTracking()
            .Include(x => x.Region)
            .OrderBy(x => x.Name)
            .Mapper(new SearchCriteriaModel(), x => x.ToModel())
            .ToListModel(_context);
    }

    public async Task<ListItemsModel<RegionModel>> GetRegions()
    {
        return await _context.Region
            .AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .Mapper(new SearchCriteriaModel(), x => x.ToModel())
            .ToListModel(_context);
    }

    public async Task<ListItemsModel<JobTypeModel>> GetJobTypes()
    {
        return await _context.JobType
            .AsNoTracking()
            .OrderBy(x => x.SortOrder)
            .Mapper(new SearchCriteriaModel(), x => x.ToModel())
            .ToListModel(_context);
    }
}
