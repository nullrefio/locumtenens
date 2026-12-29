namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class GsaPerDiemRateConfiguration : IEntityTypeConfiguration<GsaPerDiemRate>
{
    public void Configure(EntityTypeBuilder<GsaPerDiemRate> builder)
    {
        builder.HasOne(e => e.State)
            .WithMany()
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
