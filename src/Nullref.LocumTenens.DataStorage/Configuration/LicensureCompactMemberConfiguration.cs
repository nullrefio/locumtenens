namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class LicensureCompactMemberConfiguration : IEntityTypeConfiguration<LicensureCompactMember>
{
    public void Configure(EntityTypeBuilder<LicensureCompactMember> builder)
    {
        builder.HasOne(e => e.LicensureCompact)
            .WithMany(c => c.MemberList)
            .HasForeignKey(e => e.LicensureCompactId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.State)
            .WithMany()
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite (see SavedJobConfiguration).
        builder.HasIndex(e => new { e.LicensureCompactId, e.StateId }).IsUnique();
    }
}
