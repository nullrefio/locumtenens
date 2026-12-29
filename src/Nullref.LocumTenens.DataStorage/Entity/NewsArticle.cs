namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A press release / news item shown on the public News page. The seeded
/// articles are fictional, written for this mock site.
/// </summary>
public class NewsArticle : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Title = 400;
        public const int Slug = 450;
        public const int Summary = 500;
        public const int SourceUrl = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.Title)]
    public string Title { get; set; }

    /// <summary>URL-safe, unique. Built from <see cref="Title"/> via <c>SeoSlug</c> and used for
    /// the article's public URL, <c>/news/{slug}</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Slug)]
    [Indexed(isUnique: true)]
    public string Slug { get; set; }

    /// <summary>A short teaser shown on the News list. Null falls back to a truncation of
    /// <see cref="Text"/> in the mapper.</summary>
    [MaxLength(MaxLengthValues.Summary)]
    public string? Summary { get; set; }

    /// <summary>The full article body, one paragraph per entry. Stored as a list — like
    /// <c>Job.Description</c> — rather than one HTML blob, so the page can render it without
    /// sanitizing arbitrary markup.</summary>
    [Required]
    public List<string> Text { get; set; } = [];

    /// <summary>When the article was published, Distinct from
    /// <c>CreatedTimestamp</c> (when this row was inserted).</summary>
    [Required]
    [Indexed(name: "NewsArticlePostDate", columnIndex: 0)]
    [Indexed(name: "NewsArticleIsPublishedPostDate", columnIndex: 1)]
    public DateTime PostDate { get; set; }

    /// <summary>Link to an original source, for attribution. Null for an article authored in this
    /// system, which every seeded one is.</summary>
    [MaxLength(MaxLengthValues.SourceUrl)]
    public string? SourceUrl { get; set; }

    [Required]
    // The News page's default view is "published, newest first".
    [Indexed(name: "NewsArticleIsPublishedPostDate", columnIndex: 0)]
    public bool IsPublished { get; set; } = true;
}
