namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A single message in a <see cref="Conversation"/>. <see cref="SenderPartyId"/> is the only
/// participant column — there is no recipient column, because the recipients are the other
/// <see cref="ConversationParticipant"/> rows. Deletes are soft (<see cref="IsDeleted"/>) and only
/// the sender may perform one, so a thread stays coherent for everyone else who already read it.
/// </summary>
public class Message : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        /// <summary>
        /// The API-level cap on an inbound message body. The column itself is unbounded
        /// (PostgreSQL <c>text</c>) so historical messages are never truncated if this changes.
        /// </summary>
        public const int Body = 10000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "MessageConversationId", columnIndex: 0)]
    // Reading a thread is "this conversation's messages, oldest first".
    [Indexed(name: "MessageConversationIdSentTimestamp", columnIndex: 0)]
    public Guid ConversationId { get; set; }

    [Required]
    [Indexed]
    public Guid SenderPartyId { get; set; }

    [Required]
    [MaxLengthUnbounded]
    public string Body { get; set; }

    [Required]
    [Indexed(name: "MessageConversationIdSentTimestamp", columnIndex: 1)]
    public DateTime SentTimestamp { get; set; }

    [Required]
    public bool IsDeleted { get; set; }

    // Navigation properties
    public virtual Conversation Conversation { get; set; }
    public virtual Party SenderParty { get; set; }
}
