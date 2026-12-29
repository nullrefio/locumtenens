namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// Membership of a <see cref="Party"/> in a <see cref="Conversation"/>, plus that party's
/// per-thread state. This row is the inbox index: listing a caller's conversations is a single
/// seek on <see cref="PartyId"/>, and the unread count is the messages newer than
/// <see cref="LastReadTimestamp"/> that the caller did not send.
/// </summary>
public class ConversationParticipant : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    public Guid ConversationId { get; set; }

    [Required]
    [Indexed]
    // A party joins a conversation once. This is also the inbox lookup.
    public Guid PartyId { get; set; }

    public DateTime? LastReadTimestamp { get; set; }

    [Required]
    public bool IsArchived { get; set; }

    // Navigation properties
    public virtual Conversation Conversation { get; set; }
    public virtual Party Party { get; set; }
}
