using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// The clinician's choice of time. Only the clinician may send this — the facility cannot select
/// on their behalf from any endpoint, which is why there is no facility-side counterpart to it.
/// </summary>
public class SelectInterviewSlotModel : IValidatableObject, IModel
{
    [Required]
    public Guid InterviewSlotId { get; set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.ClinicianNote)]
    [AutoTrim]
    public string? ClinicianNote { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
