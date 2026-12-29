using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

/// <summary>
/// Request body for <c>FacilityUserController.CreateInvite</c> — an <c>Admin</c> adding a seat to
/// their own facility.
/// </summary>
/// <remarks>
/// <para>
/// There is no facility id here on purpose. The facility an invitation lands in comes from the
/// caller's own seat, resolved from the bearer token, so a request cannot name somebody else's
/// organization. There is no password either: the seat is created inactive with a single-use token,
/// and the invited person chooses their own password when they redeem it.
/// </para>
/// <para>
/// Unlike <c>RegisterFacilityUserModel</c> this <i>does</i> carry a <see cref="Role"/> — an
/// invitation is an existing admin deciding what the new seat may do, which is exactly the decision
/// self-registration is not allowed to make.
/// </para>
/// </remarks>
public class InviteFacilityUserModel : IValidatableObject, IModel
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
    [EnumDataType(typeof(FacilityUserRoleConstants))]
    public FacilityUserRoleConstants Role { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.JobTitle)]
    [AutoTrim]
    public string? JobTitle { get; set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? PhoneOffice { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
