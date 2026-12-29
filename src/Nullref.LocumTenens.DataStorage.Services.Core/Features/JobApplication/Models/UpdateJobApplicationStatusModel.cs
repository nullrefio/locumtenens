using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>
/// Moves an application's stage, edits the facility's private note, or both.
/// </summary>
/// <remarks>
/// <see cref="FacilityNote"/> distinguishes null from empty, and that distinction is the whole
/// reason a stage move and a note edit can share one endpoint: <b>null means "leave the note
/// alone"</b> and <b>an empty string means "clear it"</b>. Without it, dragging a card between
/// columns would silently wipe whatever the recruiter had written on it.
/// </remarks>
public class UpdateJobApplicationStatusModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(JobApplicationStatusConstants))]
    public JobApplicationStatusConstants Status { get; set; }

    [MaxLength(DbEntity.JobApplication.MaxLengthValues.FacilityNote)]
    public string? FacilityNote { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (!Enum.IsDefined(Status))
            yield return new ValidationResult("That is not a known pipeline stage.", [nameof(Status)]);
    }
}
