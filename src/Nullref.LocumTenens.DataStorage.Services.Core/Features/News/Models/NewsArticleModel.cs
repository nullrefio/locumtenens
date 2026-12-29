using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;

/// <summary>The full article, for the News detail page.</summary>
[ReadOnly(true)]
public class NewsArticleModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid NewsArticleId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Required]
    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.Summary)]
    public string? Summary { get; internal set; }

    /// <summary>The body, one paragraph per entry — see <c>DbEntity.NewsArticle.Text</c>.</summary>
    [Required]
    public IReadOnlyList<string> Text { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime PostDate { get; internal set; }

    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.SourceUrl)]
    public string? SourceUrl { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Title;
}
