using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Models;

/// <summary>
/// Request body for adding a license to the calling clinician's own profile.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="StateId"/> and <see cref="DisciplineId"/> are both required, which is the difference
/// between a row a person entered and a row the parser produced: the parsed table leaves them
/// nullable because a CV's "Licensed in Georgia" resolves to nothing useful often enough that a
/// parse must not fail over it. A clinician filling this form knows both answers, and a license
/// with no discipline cannot be matched against a posting's credential.
/// </para>
/// <para>
/// There is deliberately no <c>Status</c>. Verification is something the platform does to a
/// license, not something its holder asserts about it — a self-declared
/// <see cref="LicenseStatusConstants.Verified"/> would be worth nothing to the facility reading
/// it, and a facility only ever sees verified licenses.
/// </para>
/// <para>
/// There is no <c>IsActive</c> either. A license stops being current because it expired, which
/// <see cref="ExpireDate"/> already says; the column exists so the parser can record a CV that
/// called a license lapsed, and a clinician entering a license they no longer hold should delete
/// the row rather than flag it.
/// </para>
/// </remarks>
public class CreateClinicianLicenseModel : IValidatableObject, IModel
{
    [Required]
    public Guid StateId { get; set; }

    [Required]
    public Guid DisciplineId { get; set; }

    [Required]
    [MaxLength(DbEntity.ClinicianStateLicense.MaxLengthValues.LicenseNumber)]
    [AutoTrim]
    public string LicenseNumber { get; set; }

    [LocalDateRange]
    public LocalDate? StartDate { get; set; }

    [LocalDateRange]
    public LocalDate? ExpireDate { get; set; }

    /// <summary>
    /// Held under an interstate compact privilege rather than as a single-state license. Not
    /// derivable from the state — the privilege is a property of the individual license.
    /// </summary>
    [Required]
    public bool IsCompact { get; set; }

    /// <summary>A training or limited license rather than a full practice license.</summary>
    [Required]
    public bool IsTraining { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
        => ClinicianLicenseWriteRules.Validate(StartDate, ExpireDate);
}

/// <summary>The date rule the two license write models share, written once so they cannot drift.</summary>
internal static class ClinicianLicenseWriteRules
{
    public static IEnumerable<ValidationResult> Validate(LocalDate? startDate, LocalDate? expireDate)
    {
        if (startDate is not null && expireDate is not null && expireDate < startDate)
            yield return new ValidationResult(
                "A license cannot expire before it was issued.",
                [nameof(CreateClinicianLicenseModel.ExpireDate)]);
    }
}
