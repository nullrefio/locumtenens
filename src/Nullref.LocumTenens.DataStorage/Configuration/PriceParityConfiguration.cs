namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class PriceParityConfiguration : IEntityTypeConfiguration<PriceParity>
{
    public void Configure(EntityTypeBuilder<PriceParity> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.Year, e.StateId }).IsUnique();
    }
}
