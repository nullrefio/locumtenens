namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class StateConfiguration : IEntityTypeConfiguration<State>
{
    public void Configure(EntityTypeBuilder<State> builder)
    {
        builder.HasOne(e => e.Region)
            .WithMany(r => r.StateList)
            .HasForeignKey(e => e.RegionId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
