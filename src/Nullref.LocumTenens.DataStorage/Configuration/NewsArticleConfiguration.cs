namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class NewsArticleConfiguration : IEntityTypeConfiguration<NewsArticle>
{
    public void Configure(EntityTypeBuilder<NewsArticle> builder)
    {
        // The article body is a jsonb array of paragraphs, same treatment as Job.Description —
        // see JobConfiguration for why a primitive collection is stored this way.
        builder.PropertyJsonNeverNull(e => e.Text);
    }
}
