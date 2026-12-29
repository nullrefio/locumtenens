using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianDocument.Models;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Models;

/// <summary>
/// A clinician's public profile page — a LinkedIn-style read-only summary served at
/// <c>/lt/{slug}</c>.
/// </summary>
/// <remarks>
/// Reachable without a bearer token (<c>ClinicianController.GetPublicProfileBySlug</c> is
/// <c>[AllowAnonymous]</c>), which is a deliberate, narrow exception to the "no get clinician by
/// id" rule described on that controller — this route is reached only by the slug the clinician
/// was given, not by enumerating ids, and it exposes only what a clinician would put on a public
/// resume. See <see cref="Clinician.Utilities.Extensions.ToPublicProfileModel"/> for exactly what
/// that excludes relative to the clinician's own <see cref="ClinicianModel"/>.
/// </remarks>
[ReadOnly(true)]
public class ClinicianPublicProfileModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Slug)]
    public string Slug { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName)]
    public string FirstName { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.LastName)]
    public string LastName { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Headline)]
    public string? Headline { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.City)]
    public string? City { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? State { get; internal set; }

    public Guid? DisciplineId { get; internal set; }

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string? Discipline { get; internal set; }

    public Guid? SpecialtyId { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string? Specialty { get; internal set; }

    public int? YearsExperience { get; internal set; }

    [Required]
    public bool IsBoardCertified { get; internal set; }

    [Required]
    public bool IsBoardEligible { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.ResumeSummary)]
    public string? ResumeSummary { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.LinkedInUrl)]
    public string? LinkedInUrl { get; internal set; }

    /// <summary>
    /// The clinician's self-reported list, same as <c>Clinician.LicensedStateAbbrs</c> — not the
    /// credentialed-and-verified <c>ClinicianStateLicense</c> rows, which are never shown here.
    /// </summary>
    [Required]
    public List<string> LicensedStateAbbrs { get; internal set; } = [];

    [LocalDateRange]
    public LocalDate? AvailableFrom { get; internal set; }

    [Required]
    public bool IsOpenToWork { get; internal set; }

    [Required]
    public List<ClinicianEmploymentModel> Employment { get; internal set; } = [];

    [Required]
    public List<ClinicianEducationModel> Education { get; internal set; } = [];

    [Required]
    public List<ClinicianParsedItemModel> Certifications { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{FirstName} {LastName}";
}
