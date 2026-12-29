using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

/// <summary>
/// Facility sign-up. One request creates both the organization and its first user, because a
/// facility with no users cannot be reached and a facility user with no organization cannot post.
/// Joining an existing facility is a separate flow (an invitation), not this one — otherwise
/// anyone could attach themselves to any organization by guessing its id.
/// </summary>
/// <remarks>
/// <b>It carries no role, and never will.</b> This request creates a facility's founding seat, and
/// the service makes that seat an <c>Admin</c> — somebody has to be able to invite the second
/// person. A role field here would let an anonymous caller pick their own permissions; a seat that
/// needs a different one is invited by an admin or promoted by one afterwards.
/// </remarks>
public class RegisterFacilityUserModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.FirstName)]
    [AutoTrim]
    public string FirstName { get; set; }

    [Required]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.LastName)]
    [AutoTrim]
    public string LastName { get; set; }

    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; }

    [Required]
    [MaxLength(PasswordPolicy.MaximumLength)]
    public string Password { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.JobTitle)]
    [AutoTrim]
    public string? JobTitle { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneOffice { get; set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    [AutoTrim]
    public string FacilityName { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.City)]
    [AutoTrim]
    public string? FacilityCity { get; set; }

    public Guid? FacilityStateId { get; set; }

    [MaxLength(DbEntity.Facility.MaxLengthValues.Setting)]
    [AutoTrim]
    public string? FacilitySetting { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
