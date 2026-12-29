using System.Collections.Concurrent;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;

public interface IStateResolver
{
    DbEntity.State? Resolve(Guid id);
    DbEntity.State? Resolve(Guid? id);
    DbEntity.State? Resolve(string slugOrAbbr);
    IReadOnlyCollection<DbEntity.State> All { get; }
}

[ScopedLifetime]
public class StateResolver : ResolverBase<Guid, DbEntity.State?>, IStateResolver
{
    private readonly ConcurrentDictionary<string, List<DbEntity.State>> _all = new();

    public StateResolver(DataContext dataContext) : base(dataContext) { }

    public DbEntity.State? Resolve(Guid? id)
        // Through the base type on purpose: written as Resolve(id.Value), overload resolution prefers this
        // class's own Resolve(Guid?) over the inherited Resolve(Guid) and the call recurses forever.
        => id is null ? null : ((ResolverBase<Guid, DbEntity.State?>)this).Resolve(id.Value);

    public override DbEntity.State? Resolve(Guid id)
        => All.FirstOrDefault(x => x.Id == id);

    /// <summary>
    /// Accepts either the URL slug (<c>arkansas</c>) or the two-letter abbreviation (<c>AR</c>) —
    /// the search filter passes abbreviations, the landing-page routes pass slugs.
    /// </summary>
    public DbEntity.State? Resolve(string slugOrAbbr)
    {
        if (string.IsNullOrWhiteSpace(slugOrAbbr)) return null;
        return All.FirstOrDefault(x => string.Equals(x.Slug, slugOrAbbr, StringComparison.OrdinalIgnoreCase))
            ?? All.FirstOrDefault(x => string.Equals(x.Abbr, slugOrAbbr, StringComparison.OrdinalIgnoreCase));
    }

    public IReadOnlyCollection<DbEntity.State> All =>
        _all.GetOrAdd("_", _ => _dataContext.State.AsNoTracking().Include(x => x.Region).OrderBy(x => x.Name).ToList());
}
