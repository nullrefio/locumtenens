namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class SavedSearchConfiguration : IEntityTypeConfiguration<SavedSearch>
{
    public void Configure(EntityTypeBuilder<SavedSearch> builder)
    {
        builder.HasOne(e => e.Clinician)
            .WithMany(c => c.SavedSearchList)
            .HasForeignKey(e => e.ClinicianId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
