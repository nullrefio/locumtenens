using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Models;

/// <summary>
/// One applicant card in a facility's inbox. Carries enough of the clinician's professional
/// profile to triage without opening the application — which is the difference between an inbox a
/// recruiter works through and a list of names they have to click one by one.
/// </summary>
[ReadOnly(true)]
public class JobApplicationListModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values this model composes or truncates rather than copies from a column.</summary>
    public readonly struct MaxLengthValues
    {
        public const int ClinicianName = 250;
        public const int TextPreview = 400;
    }

    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.JobApplication.Id))]
    public Guid ApplicationId { get; internal set; }

    [Required]
    public Guid JobId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string JobReferenceId { get; internal set; }

    [Required]
    [Searchable]
    [Sortable(MappedField = nameof(DbEntity.Job.Title), MappedEntity = nameof(DbEntity.Job))]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    public string JobTitle { get; internal set; }

    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [Searchable]
    [MaxLength(MaxLengthValues.ClinicianName)]
    public string ClinicianName { get; internal set; }

    /// <summary>The URL segment of the clinician's public profile page, at <c>/lt/{slug}</c>.</summary>
    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Slug)]
    public string ClinicianSlug { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Clinician.MaxLengthValues.Email)]
    public string ClinicianEmail { get; internal set; }

    [MaxLength(DbEntity.Clinician.MaxLengthValues.Headline)]
    public string? ClinicianHeadline { get; internal set; }

    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string? ClinicianDiscipline { get; internal set; }

    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string? ClinicianSpecialty { get; internal set; }

    public int? ClinicianYearsExperience { get; internal set; }

    /// <summary>
    /// Whether the applicant already holds a license in the job's state. Precomputed here because
    /// it is the first thing a recruiter checks and the biggest predictor of whether a placement
    /// completes.
    /// </summary>
    [Required]
    public bool IsLicensedInJobState { get; internal set; }

    /// <summary>
    /// The applicant's License Planner path to the job's state under the job's credential: the chip
    /// on the card. Null only when the applicant's clinician row cannot be read. Evaluated in
    /// memory for the whole page from one batched load of the page's clinicians' license rows.
    /// This is a hint from what the clinician entered, never a verification.
    /// </summary>
    [EnumDataType(typeof(LicensePathConstants))]
    public LicensePathConstants? LicensePathForJob { get; internal set; }

    /// <summary>The clinician's messaging identity, so "Message applicant" has something to address.</summary>
    public Guid? ClinicianPartyId { get; internal set; }

    [Required]
    [Sortable]
    [EnumDataType(typeof(JobApplicationStatusConstants))]
    public JobApplicationStatusConstants Status { get; internal set; }

    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false, MappedField = nameof(DbEntity.JobApplication.CreatedTimestamp))]
    [LocalDateTimeRange]
    public LocalDateTime AppliedTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? StatusChangedTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ViewedTimestamp { get; internal set; }

    /// <summary>Drives the unread styling. Derived, not stored — it is just <c>ViewedTimestamp is null</c>.</summary>
    [Required]
    public bool IsUnread { get; internal set; }

    [Required]
    public bool IsWithdrawn { get; internal set; }

    [Required]
    public bool IsArchived { get; internal set; }

    /// <summary>The first line or so of the applicant's message, for the collapsed card.</summary>
    [MaxLength(MaxLengthValues.TextPreview)]
    public string? TextPreview { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ClinicianName} — {JobTitle}";
}
