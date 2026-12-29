using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Utilities;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Services;

public interface INewsService
{
    [QueryMethod]
    Task<PaginatedResponseModel<NewsArticleListModel>> Get(NewsListQueryModel query);
    [QueryMethod]
    Task<NewsArticleModel> GetBySlug(string slug);
}

/// <summary>
/// Reads for the public News page. Anonymous, like <c>DataController</c> — a press-release feed
/// nobody can read without signing in has no reason to exist.
/// </summary>
[ScopedLifetime]
public class NewsService : ServiceBase, INewsService
{
    public NewsService(IServiceConfiguration serviceConfiguration)
        : base(serviceConfiguration)
    {
    }

    public async Task<PaginatedResponseModel<NewsArticleListModel>> Get(NewsListQueryModel query)
    {
        var lambda = PublishedArticles()
            .WhereContainsCi(query.Search?.Trim(), x => x.Title, x => x.Summary);

        var cacher = lambda.GetQueryCountCache(_serviceConfiguration);

        return await lambda
            .Mapper(query, x => x.ToListModel())
            .ApplySort()
            .ToPagedModel(cacher);
    }

    public async Task<NewsArticleModel> GetBySlug(string slug)
    {
        return await PublishedArticles()
            .FirstOrDefaultAsync(x => x.Slug == slug)
            .ThrowIfNotFoundAsync(nameof(_context.NewsArticle))
            .ReturnAsync(x => x.ToModel());
    }

    private IQueryable<DbEntity.NewsArticle> PublishedArticles()
        => _context.NewsArticle.AsNoTracking().Where(x => x.IsPublished);
}
