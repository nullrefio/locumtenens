using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Models;

/// <summary>
/// One facility seat. The same model serves the caller's own profile and the facility's seat list,
/// which is why it carries <see cref="Role"/> and <see cref="IsActive"/> — a team screen is mostly
/// those two columns.
/// </summary>
[ReadOnly(true)]
public class FacilityUserModel : AbstractValidatableModel, IModel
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
    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Email)]
    public string Email { get; internal set; }

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    /// <summary>
    /// What this seat may do inside its facility's account. Only an <c>Admin</c> changes it, and only
    /// through <c>IFacilityUserService.UpdateFacilityUserRole</c> — registration, the invitation and
    /// the profile update all decide it elsewhere, so a seat can never promote itself.
    /// </summary>
    [Required]
    [EnumDataType(typeof(FacilityUserRoleConstants))]
    public FacilityUserRoleConstants Role { get; internal set; }

    /// <summary>
    /// False for an invited seat that has not set a password yet, and for one an admin has switched
    /// off. Both are on the seat list on purpose: the jobs, templates, interviews and offers those
    /// people created stay attributed to them, and a list that hid them would read as though those
    /// rows had no owner.
    /// </summary>
    [Required]
    public bool IsActive { get; internal set; }

    /// <summary>
    /// Whether this seat may open the site-wide Admin section (the HireHub connection). Read-only to
    /// the seat itself.
    /// </summary>
    [Required]
    public bool IsSiteAdmin { get; internal set; }

    /// <summary>Set when an admin invited this seat. Null on the facility's founding account.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? InvitedTimestamp { get; internal set; }

    /// <summary>
    /// Set the first time the invited person redeems their invitation and picks a password. An
    /// invitation with a <see cref="InvitedTimestamp"/> and no <see cref="AcceptedTimestamp"/> is a
    /// seat nobody ever took up, which is a thing an admin needs to be able to see.
    /// </summary>
    [LocalDateTimeRange]
    public LocalDateTime? AcceptedTimestamp { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.JobTitle)]
    public string? JobTitle { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.City)]
    public string? City { get; internal set; }

    public Guid? StateId { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.PostalCode)]
    public string? PostalCode { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Phone)]
    public string? PhoneOffice { get; internal set; }

    [MaxLength(DbEntity.FacilityUser.MaxLengthValues.Phone)]
    public string? PhoneMobile { get; internal set; }

    /// <summary>
    /// The messaging identity. Published because a clinician addresses a facility user by this id
    /// — which is why every seeded facility user gets a party row up front rather than lazily on
    /// first send. A lazily-created one would not exist until after the first message, so the
    /// first message could never be addressed.
    /// </summary>
    public Guid? PartyId { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
