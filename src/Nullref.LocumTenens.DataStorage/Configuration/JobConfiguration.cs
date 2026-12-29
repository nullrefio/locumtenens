namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class JobConfiguration : IEntityTypeConfiguration<Job>
{
    public void Configure(EntityTypeBuilder<Job> builder)
    {
        builder.HasOne(e => e.Discipline)
            .WithMany(d => d.JobList)
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Specialty)
            .WithMany(s => s.JobList)
            .HasForeignKey(e => e.SpecialtyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.State)
            .WithMany(s => s.JobList)
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Facility)
            .WithMany(f => f.JobList)
            .HasForeignKey(e => e.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.JobType)
            .WithMany(t => t.JobList)
            .HasForeignKey(e => e.JobTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        // A posting outlives the seat that wrote it. SetNull rather than Restrict, so deactivating
        // a recruiter is not blocked by every job they ever posted.
        builder.HasOne(e => e.CreatedByFacilityUser)
            .WithMany()
            .HasForeignKey(e => e.CreatedByFacilityUserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Primitive collections are stored as PostgreSQL jsonb columns so the seeded list data
        // (requirements, description paragraphs, highlight bullets) round-trips.
        builder.PropertyJson(e => e.Requirements);

        builder.PropertyJson(e => e.Description);

        builder.PropertyJson(e => e.Highlights);
    }
}
