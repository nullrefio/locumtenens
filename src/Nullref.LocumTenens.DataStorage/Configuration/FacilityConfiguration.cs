namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class FacilityConfiguration : IEntityTypeConfiguration<Facility>
{
    public void Configure(EntityTypeBuilder<Facility> builder)
    {
        builder.HasOne(e => e.State)
            .WithMany(s => s.FacilityList)
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
