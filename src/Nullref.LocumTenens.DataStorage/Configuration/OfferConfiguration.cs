namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class OfferConfiguration : IEntityTypeConfiguration<Offer>
{
    public void Configure(EntityTypeBuilder<Offer> builder)
    {
        builder.HasOne(e => e.JobApplication)
            .WithMany(a => a.OfferList)
            .HasForeignKey(e => e.JobApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CreatedByFacilityUser)
            .WithMany()
            .HasForeignKey(e => e.CreatedByFacilityUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
