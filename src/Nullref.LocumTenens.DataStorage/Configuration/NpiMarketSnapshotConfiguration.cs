namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class NpiMarketSnapshotConfiguration : IEntityTypeConfiguration<NpiMarketSnapshot>
{
    public void Configure(EntityTypeBuilder<NpiMarketSnapshot> builder)
    {
        // Fluent on purpose: a UNIQUE composite (see PayRateSnapshotConfiguration). One row per
        // specialty and state; the refresh job replaces it in place.
        builder.HasIndex(e => new { e.RegistrySlug, e.State })
            .IsUnique();
    }
}
