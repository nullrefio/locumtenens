using Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Utilities;

public static class Extensions
{
    /// <summary>Falls back to a truncation of the body when no summary was captured — a scraped
    /// article without its own teaser text still needs something to show on the list.</summary>
    private const int FallbackSummaryLength = 220;

    public static NewsArticleListModel ToListModel(this DbEntity.NewsArticle item)
    {
        return new NewsArticleListModel
        {
            NewsArticleId = item.Id,
            Title = item.Title,
            Slug = item.Slug,
            Summary = item.Summary ?? Truncate(item.Text.FirstOrDefault(), FallbackSummaryLength),
            PostDate = item.PostDate.ToLocalDateTime(),
        };
    }

    public static NewsArticleModel ToModel(this DbEntity.NewsArticle item)
    {
        return new NewsArticleModel
        {
            NewsArticleId = item.Id,
            Title = item.Title,
            Slug = item.Slug,
            Summary = item.Summary,
            Text = item.Text,
            PostDate = item.PostDate.ToLocalDateTime(),
            SourceUrl = item.SourceUrl,
        };
    }

    private static string? Truncate(string? value, int maxLength)
    {
        if (string.IsNullOrEmpty(value) || value.Length <= maxLength) return value;
        return value[..maxLength].TrimEnd() + "…";
    }
}
