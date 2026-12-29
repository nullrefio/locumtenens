namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class NursingHomeStaffingStateConfiguration : IEntityTypeConfiguration<NursingHomeStaffingState>
{
    public void Configure(EntityTypeBuilder<NursingHomeStaffingState> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => new { e.Quarter, e.StateId }).IsUnique();
    }
}
