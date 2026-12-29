namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class ShortageAreaCountyConfiguration : IEntityTypeConfiguration<ShortageAreaCounty>
{
    public void Configure(EntityTypeBuilder<ShortageAreaCounty> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.CountyFips, e.Discipline }).IsUnique();
    }
}
