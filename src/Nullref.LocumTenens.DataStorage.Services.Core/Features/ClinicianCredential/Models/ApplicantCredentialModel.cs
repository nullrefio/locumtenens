using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.ClinicianCredential.Models;

/// <summary>
/// Everything a facility is entitled to see of an applicant's credentials: verified licenses,
/// responded references, and whether a current resume exists. Nothing else.
/// </summary>
/// <remarks>
/// <para>
/// The shape is the rule made visible. There is no place on it for an unverified or lapsed
/// license, for a reference nobody has answered, or for a credentialing document — a facility
/// reads a license's <i>verification</i>, not the scan behind it, and a W-9 is between the
/// clinician and whoever pays them. The referee entries carry no email, phone or note, because a
/// facility calling an applicant's referees off the back of an application is exactly what that
/// omission exists to prevent; <c>Extensions.ToModel(facilityView: true)</c> is what strips them.
/// </para>
/// <para>
/// Who may ask for it at all is checked in <c>ClinicianCredentialService</c> and not in the
/// controller: the clinician must have applied to one of the caller's own postings, and the
/// caller's facility comes from their bearer token rather than from the request.
/// </para>
/// <para>
/// <see cref="LicensedStateAbbrs"/> is the clinician's own profile list, which stays authoritative
/// and is deliberately shown alongside the verified licenses rather than instead of them: the two
/// answer different questions — "what does this clinician say they hold" and "what has anyone
/// checked" — and a facility that could see only the first would read a self-declaration as a
/// verification.
/// </para>
/// </remarks>
[ReadOnly(true)]
public class ApplicantCredentialModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.FirstName + DbEntity.Clinician.MaxLengthValues.LastName + 1)]
    public string ClinicianName { get; internal set; }

    /// <summary>The states the clinician says they are licensed in — their own profile list.</summary>
    [Required]
    public List<string> LicensedStateAbbrs { get; internal set; } = [];

    /// <summary>
    /// Whether a current resume is on file. There is no download route beside it: a facility reads
    /// an applicant through the application they received, and a document route keyed on a
    /// clinician id would be a way to pull any clinician's CV without one.
    /// </summary>
    [Required]
    public bool HasCurrentResume { get; internal set; }

    /// <summary>Verified, unlapsed licenses only — ordered by state.</summary>
    [Required]
    public List<ClinicianLicenseModel> VerifiedLicenses { get; internal set; } = [];

    /// <summary>References the referee has actually answered, with their contact details removed.</summary>
    [Required]
    public List<ClinicianReferenceModel> RespondedReferences { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString()
        => $"{ClinicianName}: {VerifiedLicenses.Count} verified license(s), {RespondedReferences.Count} reference(s)";
}
