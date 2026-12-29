namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class PasswordResetTokenConfiguration : IEntityTypeConfiguration<PasswordResetToken>
{
    public void Configure(EntityTypeBuilder<PasswordResetToken> builder)
    {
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
