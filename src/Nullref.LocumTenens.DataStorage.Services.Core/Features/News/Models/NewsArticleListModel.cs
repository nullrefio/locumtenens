using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.News.Models;

/// <summary>
/// One row on the News page — everything the card needs, without the full article body.
/// </summary>
[ReadOnly(true)]
public class NewsArticleListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.NewsArticle.Id))]
    public Guid NewsArticleId { get; internal set; }

    [Required]
    [Searchable]
    [Sortable]
    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Required]
    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [Searchable]
    [MaxLength(DbEntity.NewsArticle.MaxLengthValues.Summary)]
    public string? Summary { get; internal set; }

    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    [LocalDateTimeRange]
    public LocalDateTime PostDate { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Title;
}
