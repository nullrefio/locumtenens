namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class FacilityUserConfiguration : IEntityTypeConfiguration<FacilityUser>
{
    public void Configure(EntityTypeBuilder<FacilityUser> builder)
    {
        builder.HasOne(e => e.Facility)
            .WithMany(f => f.FacilityUserList)
            .HasForeignKey(e => e.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.State)
            .WithMany(s => s.FacilityUserList)
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        // The Party side owns this relationship (Party.FacilityUserId is the FK); configured there.
    }
}
