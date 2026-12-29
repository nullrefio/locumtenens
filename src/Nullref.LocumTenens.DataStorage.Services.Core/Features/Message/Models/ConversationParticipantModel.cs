using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Models;

[ReadOnly(true)]
public class ConversationParticipantModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values composed from several columns (a display name is first + last).</summary>
    public readonly struct MaxLengthValues
    {
        public const int Name = 250;
        public const int Kind = 20;
    }

    [Required]
    public Guid PartyId { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; internal set; }

    /// <summary><c>clinician</c>, <c>facility</c>, or <c>former</c> for a deleted account.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Kind)]
    public string Kind { get; internal set; }

    /// <summary>The facility's name, when this participant is a facility user.</summary>
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string? Organization { get; internal set; }

    /// <summary>
    /// The URL segment of this participant's public profile page, at <c>/lt/{slug}</c> — set only
    /// when <see cref="Kind"/> is <c>clinician</c>. Lets a facility's inbox link out to the
    /// clinician's page without a second round trip.
    /// </summary>
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Slug)]
    public string? ClinicianSlug { get; internal set; }

    [Required]
    public bool IsSelf { get; internal set; }
}
