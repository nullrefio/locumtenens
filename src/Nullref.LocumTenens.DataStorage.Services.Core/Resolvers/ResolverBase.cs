using System.Collections.Concurrent;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;

/// <summary>
/// Base construction for a resolver of any type. A resolver is a short-term cache that transforms
/// a key into some object or value only once for the lifetime of the resolver.
/// </summary>
/// <remarks>
/// These matter more here than they do on a smaller board. Every SEO landing page turns a URL
/// segment into a lookup row before it can run a query, and the taxonomy is 257 specialties, 34
/// disciplines and 60 states — reading those tables once per request and then answering from
/// memory is the difference between one round trip and four.
///
/// This is a thread-safe object.
/// </remarks>
public abstract class ResolverBase<TKey, TResult>
    where TKey : notnull
{
    protected readonly ConcurrentDictionary<TKey, TResult> _cache = new();
    protected readonly DataContext _dataContext;

    protected ResolverBase(DataContext context)
    {
        _dataContext = context.ThrowIfArgumentNull();
    }

    public abstract TResult Resolve(TKey key);
}
