using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

public class RegisterClinicianModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName)]
    [AutoTrim]
    public string FirstName { get; set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.LastName)]
    [AutoTrim]
    public string LastName { get; set; }

    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; }

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; }

    /// <summary>
    /// Asked for at sign-up rather than deferred to the profile page. It is one dropdown, it is
    /// the single most useful thing to know about a new clinician, and it is what makes the first
    /// screen after sign-up show relevant jobs instead of everything.
    /// </summary>
    public Guid? DisciplineId { get; set; }

    public Guid? SpecialtyId { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneMobile { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
