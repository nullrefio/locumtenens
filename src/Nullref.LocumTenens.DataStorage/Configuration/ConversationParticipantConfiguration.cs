namespace Nullref.LocumTenens.DataStorage.Configuration;

internal class ConversationParticipantConfiguration : IEntityTypeConfiguration<ConversationParticipant>
{
    public void Configure(EntityTypeBuilder<ConversationParticipant> builder)
    {
        builder.HasOne(e => e.Conversation)
            .WithMany(c => c.ParticipantList)
            .HasForeignKey(e => e.ConversationId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.Party)
            .WithMany(p => p.ConversationParticipantList)
            .HasForeignKey(e => e.PartyId)
            .OnDelete(DeleteBehavior.Restrict);

        // Fluent on purpose: a UNIQUE composite. Nullref.EFCore.Extensions 2026.922.700's
        // IndexedAttribute(name, columnIndex, isUnique) drops isUnique (its constructor assigns
        // the property to itself), so the attribute form would silently build a non-unique index.
        builder.HasIndex(e => new { e.PartyId, e.ConversationId }).IsUnique();
    }
}
