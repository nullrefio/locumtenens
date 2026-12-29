namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class StateLicensingRequirementConfiguration : IEntityTypeConfiguration<StateLicensingRequirement>
{
    public void Configure(EntityTypeBuilder<StateLicensingRequirement> builder)
    {
        builder.HasOne(e => e.State)
            .WithMany()
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite (see SavedJobConfiguration).
        builder.HasIndex(e => new { e.StateId, e.DisciplineId }).IsUnique();
    }
}
