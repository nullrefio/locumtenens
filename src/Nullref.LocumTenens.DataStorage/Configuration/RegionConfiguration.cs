namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class RegionConfiguration : IEntityTypeConfiguration<Region>
{
    public void Configure(EntityTypeBuilder<Region> builder)
    {
        // Navigation to State is configured from the State side.
    }
}
