namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class DeviceTokenConfiguration : IEntityTypeConfiguration<DeviceToken>
{
    public void Configure(EntityTypeBuilder<DeviceToken> builder)
    {
        // A device token is a credential of the account, so it dies with the account — unlike
        // Party, which is a messaging identity that outlives it. Restrict rather than SetNull
        // therefore, and the account services delete the rows explicitly before the account.
        builder.HasOne(e => e.Clinician)
            .WithMany()
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.FacilityUser)
            .WithMany()
            .HasForeignKey(e => e.FacilityUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
