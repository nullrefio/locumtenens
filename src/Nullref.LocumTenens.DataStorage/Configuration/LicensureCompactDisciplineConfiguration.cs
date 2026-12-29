namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class LicensureCompactDisciplineConfiguration : IEntityTypeConfiguration<LicensureCompactDiscipline>
{
    public void Configure(EntityTypeBuilder<LicensureCompactDiscipline> builder)
    {
        builder.HasOne(e => e.LicensureCompact)
            .WithMany(c => c.DisciplineList)
            .HasForeignKey(e => e.LicensureCompactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite (see SavedJobConfiguration).
        builder.HasIndex(e => new { e.LicensureCompactId, e.DisciplineId }).IsUnique();
    }
}
