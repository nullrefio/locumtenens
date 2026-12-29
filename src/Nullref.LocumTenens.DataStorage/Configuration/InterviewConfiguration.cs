namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class InterviewConfiguration : IEntityTypeConfiguration<Interview>
{
    public void Configure(EntityTypeBuilder<Interview> builder)
    {
        builder.HasOne(e => e.JobApplication)
            .WithMany(a => a.InterviewList)
            .HasForeignKey(e => e.JobApplicationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.CreatedByFacilityUser)
            .WithMany()
            .HasForeignKey(e => e.CreatedByFacilityUserId)
            .OnDelete(DeleteBehavior.SetNull);
    }
}
