namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class MessageConfiguration : IEntityTypeConfiguration<Message>
{
    public void Configure(EntityTypeBuilder<Message> builder)
    {
        builder.HasOne(e => e.Conversation)
            .WithMany(c => c.MessageList)
            .HasForeignKey(e => e.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.SenderParty)
            .WithMany(p => p.SentMessageList)
            .HasForeignKey(e => e.SenderPartyId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
