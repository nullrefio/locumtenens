using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

/// <summary>
/// The clinician's message to the facility. Everything else about an application — who, which
/// job, when — comes from the token and the route, so this is the whole body.
/// </summary>
public class ApplyJobModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.JobApplication.MaxLengthValues.Text)]
    [AutoTrim]
    public string Text { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
