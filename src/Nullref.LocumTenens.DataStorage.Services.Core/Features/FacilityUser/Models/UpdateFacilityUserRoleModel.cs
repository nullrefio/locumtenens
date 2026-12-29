using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

/// <summary>
/// Request body for <c>FacilityUserController.UpdateRole</c>. The seat being changed comes from the
/// route and the facility from the caller's token, so this carries only the decision itself.
/// </summary>
/// <remarks>
/// An admin may demote themselves; what the service refuses is the outcome rather than the gesture,
/// so the one change it will not make is any that leaves the facility with seats but no active
/// <c>Admin</c>.
/// </remarks>
public class UpdateFacilityUserRoleModel : IValidatableObject, IModel
{
    [Required]
    [EnumDataType(typeof(FacilityUserRoleConstants))]
    public FacilityUserRoleConstants Role { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}
