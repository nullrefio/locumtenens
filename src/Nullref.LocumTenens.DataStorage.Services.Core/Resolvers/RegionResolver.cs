using System.Collections.Concurrent;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;

public interface IRegionResolver
{
    DbEntity.Region? Resolve(Guid id);
    DbEntity.Region? Resolve(Guid? id);
    DbEntity.Region? Resolve(string slug);
    IReadOnlyCollection<DbEntity.Region> All { get; }
}

[ScopedLifetime]
public class RegionResolver : ResolverBase<Guid, DbEntity.Region?>, IRegionResolver
{
    private readonly ConcurrentDictionary<string, List<DbEntity.Region>> _all = new();

    public RegionResolver(DataContext dataContext) : base(dataContext) { }

    public DbEntity.Region? Resolve(Guid? id)
        // Through the base type on purpose: written as Resolve(id.Value), overload resolution prefers this
        // class's own Resolve(Guid?) over the inherited Resolve(Guid) and the call recurses forever.
        => id is null ? null : ((ResolverBase<Guid, DbEntity.Region?>)this).Resolve(id.Value);

    public override DbEntity.Region? Resolve(Guid id)
        => All.FirstOrDefault(x => x.Id == id);

    public DbEntity.Region? Resolve(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        return All.FirstOrDefault(x => string.Equals(x.Slug, slug, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyCollection<DbEntity.Region> All =>
        _all.GetOrAdd("_", _ => _dataContext.Region.AsNoTracking().OrderBy(x => x.SortOrder).ToList());
}
