namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A message thread between two or more <see cref="Party"/> rows. There is no from/to pair on
/// <see cref="Message"/> — recipients are whoever else is on the conversation, which is what lets
/// one message table serve every thread shape.
/// <see cref="LastMessageTimestamp"/> and <see cref="LastMessagePreview"/> are denormalized from
/// the newest non-deleted message so an inbox page sorts and renders without touching the message
/// table at all.
/// </summary>
public class Conversation : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Subject = 300;
        public const int LastMessagePreview = 200;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [MaxLength(MaxLengthValues.Subject)]
    public string? Subject { get; set; }

    /// <summary>The job the thread is about, when it started from an application.</summary>
    public Guid? JobId { get; set; }

    [Required]
    [Indexed]
    public DateTime LastMessageTimestamp { get; set; }

    [MaxLength(MaxLengthValues.LastMessagePreview)]
    public string? LastMessagePreview { get; set; }

    // Navigation properties
    public virtual Job? Job { get; set; }
    public virtual List<ConversationParticipant> ParticipantList { get; set; } = [];
    public virtual List<Message> MessageList { get; set; } = [];
}
