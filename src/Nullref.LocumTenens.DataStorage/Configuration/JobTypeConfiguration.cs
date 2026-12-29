namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class JobTypeConfiguration : IEntityTypeConfiguration<JobType>
{
    public void Configure(EntityTypeBuilder<JobType> builder)
    {
        // Navigation to Job is configured from the Job side.
    }
}
