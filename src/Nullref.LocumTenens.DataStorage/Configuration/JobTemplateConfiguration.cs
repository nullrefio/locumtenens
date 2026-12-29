namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class JobTemplateConfiguration : IEntityTypeConfiguration<JobTemplate>
{
    public void Configure(EntityTypeBuilder<JobTemplate> builder)
    {
        builder.HasOne(e => e.Facility)
            .WithMany()
            .HasForeignKey(e => e.FacilityId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Discipline)
            .WithMany()
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Specialty)
            .WithMany()
            .HasForeignKey(e => e.SpecialtyId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.JobType)
            .WithMany()
            .HasForeignKey(e => e.JobTypeId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.State)
            .WithMany()
            .HasForeignKey(e => e.StateId)
            .OnDelete(DeleteBehavior.Restrict);

        // A template outlives the seat that wrote it — deactivating a recruiter must not take
        // their templates with them, and must not fail because a template still points at them.
        builder.HasOne(e => e.CreatedByFacilityUser)
            .WithMany()
            .HasForeignKey(e => e.CreatedByFacilityUserId)
            .OnDelete(DeleteBehavior.SetNull);

        // Same jsonb treatment the Job columns get, for the same reason.
        builder.PropertyJson(e => e.Requirements);
        builder.PropertyJson(e => e.Description);
        builder.PropertyJson(e => e.Highlights);
    }
}
