using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

/// <summary>
/// One row in the inbox. Rendered entirely from the denormalized columns on
/// <c>Conversation</c> plus this caller's participant row — listing an inbox never reads the
/// message table.
/// </summary>
[ReadOnly(true)]
public class ConversationListModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ConversationId { get; internal set; }

    [MaxLength(DbEntity.Conversation.MaxLengthValues.Subject)]
    public string? Subject { get; internal set; }

    public Guid? JobId { get; internal set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string? JobReferenceId { get; internal set; }

    [MaxLength(DbEntity.Conversation.MaxLengthValues.LastMessagePreview)]
    public string? LastMessagePreview { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime LastMessageTimestamp { get; internal set; }

    [Required]
    public int UnreadCount { get; internal set; }

    [Required]
    public bool IsArchived { get; internal set; }

    [Required]
    public List<ConversationParticipantModel> Participants { get; internal set; } = [];
}
