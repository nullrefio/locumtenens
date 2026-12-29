using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

/// <summary>
/// One facility seat as a clinician may see it when deciding who to message —
/// <c>FacilityUserController.GetContacts</c> is <c>[AllowAnonymous]</c> (a clinician's bearer token
/// cannot satisfy the controller's <c>facility</c>-role gate), so this model carries only what is
/// safe to hand to any caller: no <see cref="FacilityUserModel.Email"/>,
/// <see cref="FacilityUserModel.PhoneOffice"/>, <see cref="FacilityUserModel.PhoneMobile"/> or
/// <see cref="FacilityUserModel.PostalCode"/>. A message is addressed through the platform via
/// <see cref="PartyId"/>, not by handing out a direct line.
/// </summary>
[ReadOnly(true)]
public class FacilityContactModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid FacilityUserId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.LastName)]
    public string LastName { get; internal set; }

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    [Required]
    [EnumDataType(typeof(FacilityUserRoleConstants))]
    public FacilityUserRoleConstants Role { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.JobTitle)]
    public string? JobTitle { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? State { get; internal set; }

    /// <summary>The messaging identity used to address this seat. See <see cref="FacilityUserModel.PartyId"/>.</summary>
    public Guid? PartyId { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
