namespace Nullref.LocumTenens.DataStorage.Configuration;

/// <remarks>
/// The relationships every parsed-resume table shares. <c>WithMany()</c> with no inverse on
/// purpose: nineteen collection navigations on <see cref="Clinician"/> would be nineteen
/// things a mapper could forget to <c>Include</c> (lazy loading is off), and every read of these
/// rows is already "this clinician's, in sort order" — a query, not a graph walk.
/// </remarks>
internal class ClinicianCommunityActivityConfiguration : IEntityTypeConfiguration<ClinicianCommunityActivity>
{
    public void Configure(EntityTypeBuilder<ClinicianCommunityActivity> builder)
    {
        builder.HasOne(e => e.Clinician)
            .WithMany()
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        // Restrict, like every other relationship in this schema — ContextBase turns cascade
        // deletes off globally, so asking for one here would be a lie the migration does not
        // honor. ClinicianDocumentService.DeleteParsedRows deletes these rows explicitly before
        // the document they belong to, which is also what makes the in-memory provider the tests
        // use behave the same way PostgreSQL does.
        builder.HasOne(e => e.ClinicianDocument)
            .WithMany()
            .HasForeignKey(e => e.ClinicianDocumentId)
            .OnDelete(DeleteBehavior.Restrict);

        // A fluent HasIndex on purpose (standards.md §3, exception (b)): the key includes a
        // property inherited from a base class, which an [Indexed] attribute cannot reach.
        builder.HasIndex(e => new { e.ClinicianId, e.SortOrder });
    }
}
