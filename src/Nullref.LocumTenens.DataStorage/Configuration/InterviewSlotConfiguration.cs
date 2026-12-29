namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class InterviewSlotConfiguration : IEntityTypeConfiguration<InterviewSlot>
{
    public void Configure(EntityTypeBuilder<InterviewSlot> builder)
    {
        builder.HasOne(e => e.Interview)
            .WithMany(i => i.SlotList)
            .HasForeignKey(e => e.InterviewId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
