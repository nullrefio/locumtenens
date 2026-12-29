namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class OccupationWageConfiguration : IEntityTypeConfiguration<OccupationWage>
{
    public void Configure(EntityTypeBuilder<OccupationWage> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.SocCode, e.Year, e.StateId }).IsUnique();
    }
}
