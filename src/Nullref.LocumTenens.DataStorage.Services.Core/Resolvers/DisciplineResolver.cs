using System.Collections.Concurrent;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;

public interface IDisciplineResolver
{
    DbEntity.Discipline? Resolve(Guid id);
    DbEntity.Discipline? Resolve(Guid? id);
    DbEntity.Discipline? Resolve(string slug);
    DbEntity.Discipline? ResolveByCode(string code);
    IReadOnlyCollection<DbEntity.Discipline> All { get; }
}

[ScopedLifetime]
public class DisciplineResolver : ResolverBase<Guid, DbEntity.Discipline?>, IDisciplineResolver
{
    private readonly ConcurrentDictionary<string, List<DbEntity.Discipline>> _all = new();

    public DisciplineResolver(DataContext dataContext) : base(dataContext) { }

    public DbEntity.Discipline? Resolve(Guid? id)
        // Through the base type on purpose: written as Resolve(id.Value), overload resolution prefers this
        // class's own Resolve(Guid?) over the inherited Resolve(Guid) and the call recurses forever.
        => id is null ? null : ((ResolverBase<Guid, DbEntity.Discipline?>)this).Resolve(id.Value);

    public override DbEntity.Discipline? Resolve(Guid id)
        => All.FirstOrDefault(x => x.Id == id);

    /// <summary>
    /// Resolves a URL segment against the slug, then falls back to the credential code. A job
    /// detail URL carries the raw credential (<c>/allergy-jobs/<b>dnp</b>/arkansas/job-4K9QXTA2</c>)
    /// while a landing page carries the spelled-out slug (<c>/nurse-practitioner-jobs</c>), and
    /// both have to land on the same row.
    /// </summary>
    public DbEntity.Discipline? Resolve(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        var normalized = slug.StripJobsSuffix();
        return All.FirstOrDefault(x => string.Equals(x.Slug, normalized, StringComparison.OrdinalIgnoreCase))
            ?? ResolveByCode(normalized);
    }

    public DbEntity.Discipline? ResolveByCode(string code)
    {
        if (string.IsNullOrWhiteSpace(code)) return null;
        return All.FirstOrDefault(x => string.Equals(x.Code, code, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyCollection<DbEntity.Discipline> All =>
        _all.GetOrAdd("_", _ => _dataContext.Discipline.AsNoTracking().OrderBy(x => x.SortOrder).ToList());
}
