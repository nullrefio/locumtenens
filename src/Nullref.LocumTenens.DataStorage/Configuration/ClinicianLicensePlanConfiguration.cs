namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class ClinicianLicensePlanConfiguration : IEntityTypeConfiguration<ClinicianLicensePlan>
{
    public void Configure(EntityTypeBuilder<ClinicianLicensePlan> builder)
    {
        builder.HasOne(e => e.Clinician)
            .WithMany()
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.TargetState)
            .WithMany()
            .HasForeignKey(e => e.TargetStateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite (see SavedJobConfiguration).
        builder.HasIndex(e => new { e.ClinicianId, e.TargetStateId, e.DisciplineId }).IsUnique();
    }
}
