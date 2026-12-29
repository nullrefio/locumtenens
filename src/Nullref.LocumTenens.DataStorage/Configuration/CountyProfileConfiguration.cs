namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class CountyProfileConfiguration : IEntityTypeConfiguration<CountyProfile>
{
    public void Configure(EntityTypeBuilder<CountyProfile> builder)
    {
        builder.HasOne(e => e.State).WithMany().HasForeignKey(e => e.StateId).OnDelete(DeleteBehavior.Restrict);
        builder.HasIndex(e => e.CountyFips).IsUnique();
    }
}
