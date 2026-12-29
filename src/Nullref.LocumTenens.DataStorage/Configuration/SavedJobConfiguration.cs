namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class SavedJobConfiguration : IEntityTypeConfiguration<SavedJob>
{
    public void Configure(EntityTypeBuilder<SavedJob> builder)
    {
        builder.HasOne(e => e.Clinician)
            .WithMany(c => c.SavedJobList)
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Job)
            .WithMany(j => j.SavedJobList)
            .HasForeignKey(e => e.JobId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique (its constructor assigns
        // the property to itself), so the attribute form would silently build a non-unique index.
        builder.HasIndex(e => new { e.ClinicianId, e.JobId }).IsUnique();
    }
}
