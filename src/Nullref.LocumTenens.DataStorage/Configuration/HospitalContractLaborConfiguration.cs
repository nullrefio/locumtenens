namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class HospitalContractLaborConfiguration : IEntityTypeConfiguration<HospitalContractLabor>
{
    public void Configure(EntityTypeBuilder<HospitalContractLabor> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.Ccn).IsUnique();
    }
}
