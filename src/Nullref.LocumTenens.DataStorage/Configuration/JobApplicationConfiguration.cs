namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class JobApplicationConfiguration : IEntityTypeConfiguration<JobApplication>
{
    public void Configure(EntityTypeBuilder<JobApplication> builder)
    {
        builder.HasOne(e => e.Clinician)
            .WithMany(c => c.JobApplicationList)
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Job)
            .WithMany(j => j.JobApplicationList)
            .HasForeignKey(e => e.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique (its constructor assigns
        // the property to itself), so the attribute form would silently build a non-unique index.
        builder.HasIndex(e => new { e.ClinicianId, e.JobId }).IsUnique();
    }
}
