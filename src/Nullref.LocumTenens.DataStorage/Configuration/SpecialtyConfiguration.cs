namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class SpecialtyConfiguration : IEntityTypeConfiguration<Specialty>
{
    public void Configure(EntityTypeBuilder<Specialty> builder)
    {
        builder.HasOne(e => e.Discipline)
            .WithMany(d => d.SpecialtyList)
            .HasForeignKey(e => e.DisciplineId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
