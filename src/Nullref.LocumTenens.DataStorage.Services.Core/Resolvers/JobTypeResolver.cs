using System.Collections.Concurrent;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;

public interface IJobTypeResolver
{
    DbEntity.JobType? Resolve(Guid id);
    DbEntity.JobType? Resolve(Guid? id);
    DbEntity.JobType? Resolve(string slug);
    IReadOnlyCollection<DbEntity.JobType> All { get; }
}

[ScopedLifetime]
public class JobTypeResolver : ResolverBase<Guid, DbEntity.JobType?>, IJobTypeResolver
{
    private readonly ConcurrentDictionary<string, List<DbEntity.JobType>> _all = new();

    public JobTypeResolver(DataContext dataContext) : base(dataContext) { }

    public DbEntity.JobType? Resolve(Guid? id)
        // Through the base type on purpose: written as Resolve(id.Value), overload resolution prefers this
        // class's own Resolve(Guid?) over the inherited Resolve(Guid) and the call recurses forever.
        => id is null ? null : ((ResolverBase<Guid, DbEntity.JobType?>)this).Resolve(id.Value);

    public override DbEntity.JobType? Resolve(Guid id)
        => All.FirstOrDefault(x => x.Id == id);

    public DbEntity.JobType? Resolve(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        return All.FirstOrDefault(x => string.Equals(x.Slug, slug, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyCollection<DbEntity.JobType> All =>
        _all.GetOrAdd("_", _ => _dataContext.JobType.AsNoTracking().OrderBy(x => x.SortOrder).ToList());
}
