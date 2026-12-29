namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class NursingHomeStaffingConfiguration : IEntityTypeConfiguration<NursingHomeStaffing>
{
    public void Configure(EntityTypeBuilder<NursingHomeStaffing> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.ProviderNumber, e.Quarter }).IsUnique();
    }
}
