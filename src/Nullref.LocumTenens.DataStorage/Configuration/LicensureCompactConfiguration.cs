namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class LicensureCompactConfiguration : IEntityTypeConfiguration<LicensureCompact>
{
    public void Configure(EntityTypeBuilder<LicensureCompact> builder)
    {
        // Reference data: no foreign keys of its own.
    }
}
