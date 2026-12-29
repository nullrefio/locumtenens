using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Services;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Tests.Features.News.Services;

/// <summary>
/// The public News page. Only published articles exist as far as a visitor is concerned.
/// </summary>
public class NewsServiceTests : TestBase
{
    private readonly NewsService _sut;

    public NewsServiceTests(ITestOutputHelper outputHelper) : base(outputHelper)
    {
        _sut = GetService<NewsService>();
    }

    [Fact]
    public async Task Get_ListsPublishedArticles_Only()
    {
        var published = AddArticle("published-piece", isPublished: true);
        var draft = AddArticle("draft-piece", isPublished: false);

        var result = await _sut.Get(new NewsListQueryModel { PageSize = 50 });

        Assert.Contains(result.Items, x => x.NewsArticleId == published.Id);
        Assert.DoesNotContain(result.Items, x => x.NewsArticleId == draft.Id);
    }

    [Fact]
    public async Task GetBySlug_ReturnsTheArticleWithItsText()
    {
        AddArticle("a-real-article", isPublished: true);

        var result = await _sut.GetBySlug("a-real-article");

        Assert.Equal("a-real-article", result.Slug);
        Assert.Equal(new[] { "First paragraph.", "Second paragraph." }, result.Text);
    }

    /// <summary>An unpublished article is a 404, not a 403: it does not exist to a visitor.</summary>
    [Fact]
    public async Task GetBySlug_AnUnpublishedOrUnknownArticle_IsNotFound()
    {
        AddArticle("not-yet", isPublished: false);

        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetBySlug("not-yet"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => _sut.GetBySlug("never-existed"));
    }

    private DbEntity.NewsArticle AddArticle(string slug, bool isPublished)
    {
        var article = new DbEntity.NewsArticle
        {
            Title = $"Title for {slug}",
            Slug = slug,
            Summary = "A summary.",
            Text = ["First paragraph.", "Second paragraph."],
            PostDate = DateTime.UtcNow.AddDays(-3),
            IsPublished = isPublished,
        };
        context.NewsArticle.Add(article);
        context.SaveChanges();
        context.ChangeTracker.Clear();
        return article;
    }
}
