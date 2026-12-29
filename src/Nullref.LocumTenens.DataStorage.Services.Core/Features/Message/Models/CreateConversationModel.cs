using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

/// <summary>
/// Starts a thread. The caller's own party is added automatically and must not be listed in
/// <see cref="RecipientPartyIds"/>.
/// </summary>
public class CreateConversationModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Conversation.MaxLengthValues.Subject)]
    [AutoTrim]
    public string? Subject { get; set; }

    /// <summary>The job the thread is about, when it started from an application.</summary>
    public Guid? JobId { get; set; }

    [Required]
    [MinLength(1)]
    public List<Guid> RecipientPartyIds { get; set; } = [];

    [Required]
    [MaxLength(DbEntity.Message.MaxLengthValues.Body)]
    [AutoTrim]
    public string Body { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
