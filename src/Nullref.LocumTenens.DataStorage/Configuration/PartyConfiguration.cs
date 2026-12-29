namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class PartyConfiguration : IEntityTypeConfiguration<Party>
{
    public void Configure(EntityTypeBuilder<Party> builder)
    {
        // One party per account, and SetNull on delete: a messaging identity outlives the
        // credentials that created it, so deleting an account detaches its party rather than
        // cascading through every conversation it ever took part in.
        builder.HasOne(e => e.Clinician)
            .WithOne(c => c.Party)
            .HasForeignKey<Party>(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.FacilityUser)
            .WithOne(u => u.Party)
            .HasForeignKey<Party>(e => e.FacilityUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
