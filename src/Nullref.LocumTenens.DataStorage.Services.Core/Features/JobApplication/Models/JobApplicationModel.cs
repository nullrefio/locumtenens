using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>
/// The full application as the facility sees it.
/// </summary>
/// <remarks>
/// A <b>strict superset</b> of <see cref="JobApplicationListModel"/> — keep it that way. A field
/// present on the card but missing here is a null on the detail page that no server-render smoke
/// test can catch, because the page behind it is authenticated and renders as a redirect.
/// </remarks>
[ReadOnly(true)]
public class JobApplicationModel : JobApplicationListModel
{
    [Required]
    [MaxLength(DbEntity.JobApplication.MaxLengthValues.Text)]
    public string Text { get; internal set; }

    /// <summary>The facility's private working note. Never present on any clinician-facing model.</summary>
    [MaxLength(DbEntity.JobApplication.MaxLengthValues.FacilityNote)]
    public string? FacilityNote { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Phone)]
    public string? ClinicianPhoneMobile { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.City)]
    public string? ClinicianCity { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? ClinicianState { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.NpiNumber)]
    public string? ClinicianNpiNumber { get; internal set; }

    /// <summary>
    /// What the NPI registry said about this applicant's NPI and last name. Status only: the exclusion
    /// flag and the registry's own details are never shown to a facility.
    /// </summary>
    [Required]
    [EnumDataType(typeof(NpiCheckStatusConstants))]
    public NpiCheckStatusConstants ClinicianNpiStatus { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.ResumeSummary)]
    public string? ClinicianResumeSummary { get; internal set; }

    /// <summary>
    /// Whether the clinician has a current resume document on file. Set by the service, not the
    /// entity mapper — knowing this means a query against <c>ClinicianDocument</c>, which
    /// <see cref="Extensions.ToModel"/> has no access to. Lets the facility's detail page show or
    /// hide the download action without a request that 404s to find out.
    /// </summary>
    [Required]
    public bool ClinicianHasResume { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.LinkedInUrl)]
    public string? ClinicianLinkedInUrl { get; internal set; }

    [Required]
    public List<string> ClinicianLicensedStateAbbrs { get; internal set; } = [];

    [LocalDateRange]
    public LocalDate? ClinicianAvailableFrom { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string JobStateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string JobState { get; internal set; }
}
