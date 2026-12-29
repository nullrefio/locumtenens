using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Models;

/// <summary>
/// Request body for naming a referee.
/// </summary>
/// <remarks>
/// There is no <c>Status</c> on it: a reference starts <see cref="ReferenceStatusConstants.Pending"/>
/// and moves only through <c>ClinicianCredentialService.RequestReference</c> and the referee's own
/// answer. A clinician declaring their own referee
/// <see cref="ReferenceStatusConstants.Responded"/> would be worth nothing to the facility reading
/// it, and a facility only ever sees responded references.
/// </remarks>
public class CreateClinicianReferenceModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.FormattedName)]
    [AutoTrim]
    public string Name { get; set; }

    /// <summary>How the referee knows the clinician. Required here, unlike on a parsed row, because
    /// a referee a facility cannot place is a referee that adds nothing to an application.</summary>
    [Required]
    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.Relationship)]
    [AutoTrim]
    public string Relationship { get; set; }

    /// <summary>The referee's own job title.</summary>
    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.Position)]
    [AutoTrim]
    public string? Position { get; set; }

    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.Organization)]
    [AutoTrim]
    public string? Organization { get; set; }

    /// <summary>
    /// Required, because <c>RequestReference</c> has nowhere to send a request without it — a
    /// referee with no address is a name, and the reference workflow cannot start from a name.
    /// </summary>
    [Required]
    [EmailAddress]
    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.Email)]
    [AutoTrim]
    public string Email { get; set; }

    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.Phone)]
    [AutoTrim]
    public string? Phone { get; set; }

    [MaxLength(DbEntity.ClinicianReference.MaxLengthValues.Location)]
    [AutoTrim]
    public string? Location { get; set; }

    /// <summary>
    /// Lands on the unbounded <c>Text</c> column, so this cap is the API's alone — lowering it
    /// later can never truncate a note already stored.
    /// </summary>
    [MaxLength(ClinicianReferenceWriteRules.MaxNotesLength)]
    [AutoTrim]
    public string? Notes { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>The one cap the two reference write models share, written once so they cannot drift.</summary>
internal static class ClinicianReferenceWriteRules
{
    /// <summary>
    /// API-level cap on the note. The column is unbounded PostgreSQL <c>text</c> — it also holds
    /// whatever block of prose a CV's references section carried, which is why the column has no
    /// width of its own.
    /// </summary>
    public const int MaxNotesLength = 4000;
}
