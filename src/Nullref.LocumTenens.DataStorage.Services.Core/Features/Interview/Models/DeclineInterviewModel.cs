using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// The clinician turning an invitation down, with the reason if they gave one. The round is kept
/// rather than deleted — a declined interview is part of what happened on the application.
/// </summary>
public class DeclineInterviewModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Interview.MaxLengthValues.ClinicianNote)]
    [AutoTrim]
    public string? ClinicianNote { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
