namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class WorkforceProjectionConfiguration : IEntityTypeConfiguration<WorkforceProjection>
{
    public void Configure(EntityTypeBuilder<WorkforceProjection> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        // StateId is null for the national row; PostgreSQL treats nulls as distinct, so the loader enforces
        // one national row per key itself.
        builder.HasIndex(e => new { e.Profession, e.Rurality, e.Year, e.StateId }).IsUnique();
    }
}
