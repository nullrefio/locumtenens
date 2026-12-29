namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class PayRateSnapshotConfiguration : IEntityTypeConfiguration<PayRateSnapshot>
{
    public void Configure(EntityTypeBuilder<PayRateSnapshot> builder)
    {
        // Rolled-up cells are null on the axes they roll up, so snapshots are deleted and rewritten
        // with their roll-ups, never updated in place: the snapshot job is the only writer.
        builder.HasOne(e => e.Specialty)
            .WithMany()
            .HasForeignKey(e => e.SpecialtyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.State)
            .WithMany()
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite (see SavedJobConfiguration). Nulls are NOT distinct,
        // so two "whole country" cells for the same day and unit collide instead of both being kept.
        builder.HasIndex(e => new { e.SnapshotDate, e.DisciplineId, e.SpecialtyId, e.StateId, e.CompUnit })
            .IsUnique()
            .AreNullsDistinct(false);
    }
}
