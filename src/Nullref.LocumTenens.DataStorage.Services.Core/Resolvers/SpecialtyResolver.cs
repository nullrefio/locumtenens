using System.Collections.Concurrent;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;

public interface ISpecialtyResolver
{
    DbEntity.Specialty? Resolve(Guid id);
    DbEntity.Specialty? Resolve(Guid? id);
    DbEntity.Specialty? Resolve(string slug);
    IReadOnlyCollection<DbEntity.Specialty> All { get; }
}

[ScopedLifetime]
public class SpecialtyResolver : ResolverBase<Guid, DbEntity.Specialty?>, ISpecialtyResolver
{
    private readonly ConcurrentDictionary<string, List<DbEntity.Specialty>> _all = new();

    public SpecialtyResolver(DataContext dataContext) : base(dataContext) { }

    public DbEntity.Specialty? Resolve(Guid? id)
        // Through the base type on purpose: written as Resolve(id.Value), overload resolution prefers this
        // class's own Resolve(Guid?) over the inherited Resolve(Guid) and the call recurses forever.
        => id is null ? null : ((ResolverBase<Guid, DbEntity.Specialty?>)this).Resolve(id.Value);

    public override DbEntity.Specialty? Resolve(Guid id)
        => All.FirstOrDefault(x => x.Id == id);

    /// <summary>
    /// Resolves a URL segment. The public form carries a <c>-jobs</c> suffix
    /// (<c>/allergy-jobs</c>) that the stored slug does not, so it is stripped first.
    /// </summary>
    public DbEntity.Specialty? Resolve(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug)) return null;
        var normalized = slug.StripJobsSuffix();
        return All.FirstOrDefault(x => string.Equals(x.Slug, normalized, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyCollection<DbEntity.Specialty> All =>
        _all.GetOrAdd("_", _ => _dataContext.Specialty.AsNoTracking().Include(x => x.Discipline).ToList());
}
