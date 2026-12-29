namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class ClinicianDocumentConfiguration : IEntityTypeConfiguration<ClinicianDocument>
{
    public void Configure(EntityTypeBuilder<ClinicianDocument> builder)
    {
        // Restrict, like every other relationship in this schema — ContextBase disables cascade
        // delete globally. Deleting a document goes through ClinicianDocumentService.DeleteDocument,
        // which clears the parsed rows first.
        builder.HasOne(e => e.Clinician)
            .WithMany()
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);

        // The parse warnings round-trip as a jsonb array, the same way Job.Requirements does.
        builder.PropertyJson(e => e.ParseWarnings);
    }
}
