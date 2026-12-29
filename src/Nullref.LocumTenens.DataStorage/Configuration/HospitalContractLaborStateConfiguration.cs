namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class HospitalContractLaborStateConfiguration : IEntityTypeConfiguration<HospitalContractLaborState>
{
    public void Configure(EntityTypeBuilder<HospitalContractLaborState> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.StateId).IsUnique();
    }
}
