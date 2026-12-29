namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class ClinicianConfiguration : IEntityTypeConfiguration<Clinician>
{
    public void Configure(EntityTypeBuilder<Clinician> builder)
    {
        builder.HasOne(e => e.State)
            .WithMany(s => s.ClinicianList)
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Discipline)
            .WithMany(d => d.ClinicianList)
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.SetNull);

        builder.HasOne(e => e.Specialty)
            .WithMany(s => s.ClinicianList)
            .HasForeignKey(e => e.SpecialtyId)
            .OnDelete(DeleteBehavior.SetNull);

        // Licensed states round-trip as a PostgreSQL jsonb array of two-letter abbreviations.
        builder.PropertyJson(e => e.LicensedStateAbbrs);
    }
}
