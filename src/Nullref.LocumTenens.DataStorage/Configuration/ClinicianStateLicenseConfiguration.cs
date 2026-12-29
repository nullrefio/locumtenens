namespace Nullref.LocumTenens.DataStorage.Configuration;

/// <remarks>
/// The relationships every parsed-resume table shares. <c>WithMany()</c> with no inverse on
/// purpose: nineteen collection navigations on <see cref="Clinician"/> would be nineteen
/// things a mapper could forget to <c>Include</c> (lazy loading is off), and every read of these
/// rows is already "this clinician's, in sort order" — a query, not a graph walk.
/// </remarks>
internal class ClinicianStateLicenseConfiguration : IEntityTypeConfiguration<ClinicianStateLicense>
{
    public void Configure(EntityTypeBuilder<ClinicianStateLicense> builder)
    {
        builder.HasOne(e => e.Clinician)
            .WithMany()
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.ClinicianDocument)
            .WithMany()
            .HasForeignKey(e => e.ClinicianDocumentId)
            .OnDelete(DeleteBehavior.Restrict);

        // A state is taxonomy: deleting one out from under a license row should fail loudly rather
        // than quietly discard the license.
        builder.HasOne(e => e.State)
            .WithMany()
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        // A credential is held under a discipline; deleting one out from under a license should
        // fail loudly, exactly as State does.
        builder.HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
