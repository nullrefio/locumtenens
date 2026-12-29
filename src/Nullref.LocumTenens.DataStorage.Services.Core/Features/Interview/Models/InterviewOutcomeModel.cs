using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// Request body for the three facility-side endings — cancel, complete and no-show. One model for
/// all three because they carry the same thing: the facility's note about what happened. The verb
/// is the route, not a field, so a client cannot post "complete" with a status of "cancelled".
/// </summary>
/// <remarks>
/// A null <see cref="FacilityNote"/> means "leave the existing note alone" and an empty string
/// means "clear it", the same distinction the application board's status update draws.
/// </remarks>
public class InterviewOutcomeModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Interview.MaxLengthValues.FacilityNote)]
    [AutoTrim]
    public string? FacilityNote { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
