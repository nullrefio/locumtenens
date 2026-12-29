namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class PostingsIndexConfiguration : IEntityTypeConfiguration<PostingsIndex>
{
    public void Configure(EntityTypeBuilder<PostingsIndex> builder)
    {
        builder.HasIndex(e => new { e.Sector, e.Series, e.Date }).IsUnique();
    }
}
