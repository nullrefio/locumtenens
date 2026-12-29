using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

[ReadOnly(true)]
public class MessageModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values composed from several columns (a display name is first + last).</summary>
    public readonly struct MaxLengthValues
    {
        public const int SenderName = 250;
    }

    [Required]
    public Guid MessageId { get; internal set; }

    [Required]
    public Guid ConversationId { get; internal set; }

    [Required]
    public Guid SenderPartyId { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.SenderName)]
    public string SenderName { get; internal set; }

    [Required]
    public bool IsFromSelf { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Message.MaxLengthValues.Body)]
    public string Body { get; internal set; }

    /// <summary>UTC, serialized without an offset marker. Clients must re-anchor before display.</summary>
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime SentTimestamp { get; internal set; }

    /// <summary>Only the sender may delete, so this is the sender check, resolved server-side.</summary>
    [Required]
    public bool CanDelete { get; internal set; }
}
