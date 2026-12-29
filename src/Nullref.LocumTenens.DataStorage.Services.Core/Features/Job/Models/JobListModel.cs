using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// One row in a search result. Carries everything a result card renders plus everything the
/// card's link needs to build the job's canonical URL
/// (<c>/{specialtySlug}-jobs/{disciplineSlug}/{stateSlug}/job-{referenceId}</c>) — which is why
/// the three slugs are on the list model and not just the detail model.
/// </summary>
[ReadOnly(true)]
public class JobListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.Job.Id))]
    public Guid JobId { get; internal set; }

    [Required]
    [Searchable]
    [Sortable]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string ReferenceId { get; internal set; }

    [Required]
    [Searchable]
    [Sortable]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Searchable]
    [MaxLength(DbEntity.Job.MaxLengthValues.Summary)]
    public string? Summary { get; internal set; }

    [Required]
    public Guid SpecialtyId { get; internal set; }

    [Required]
    [Sortable(MappedField = nameof(DbEntity.Specialty.Name), MappedEntity = nameof(DbEntity.Specialty))]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string Specialty { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string SpecialtySlug { get; internal set; }

    [Required]
    public Guid DisciplineId { get; internal set; }

    [Required]
    [Sortable(MappedField = nameof(DbEntity.Discipline.Name), MappedEntity = nameof(DbEntity.Discipline))]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string Discipline { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    public string DisciplineSlug { get; internal set; }

    [Required]
    public Guid JobTypeId { get; internal set; }

    [Required]
    [DisplayName("Job Type")]
    [Sortable(MappedField = nameof(DbEntity.JobType.Name), MappedEntity = nameof(DbEntity.JobType))]
    [MaxLength(DbEntity.JobType.MaxLengthValues.Name)]
    public string JobType { get; internal set; }

    [Required]
    public Guid StateId { get; internal set; }

    [Required]
    [Sortable(MappedField = nameof(DbEntity.State.Name), MappedEntity = nameof(DbEntity.State))]
    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string State { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string StateAbbr { get; internal set; }

    [Required]
    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    public string StateSlug { get; internal set; }

    [Required]
    public Guid RegionId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Region.MaxLengthValues.Name)]
    public string Region { get; internal set; }

    [Required]
    [Searchable]
    [Sortable]
    [MaxLength(DbEntity.Job.MaxLengthValues.City)]
    public string City { get; internal set; }

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [Sortable(MappedField = nameof(DbEntity.Facility.Name), MappedEntity = nameof(DbEntity.Facility))]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Setting)]
    public string? Setting { get; internal set; }

    [Required]
    [Sortable]
    [LocalDateTimeRange]
    public LocalDateTime StartDate { get; internal set; }

    [Sortable]
    [LocalDateTimeRange]
    public LocalDateTime? EndDate { get; internal set; }

    [Required]
    [Sortable]
    public int DurationWeeks { get; internal set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.HoursPerWeek)]
    public string? HoursPerWeek { get; internal set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Shift)]
    public string? Shift { get; internal set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Call)]
    public string? Call { get; internal set; }

    [Required]
    [DisplayName("Compensation Unit")]
    [Sortable]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    [Required]
    [DisplayName("Compensation")]
    [Sortable]
    public decimal CompValue { get; internal set; }

    /// <summary>The top of the quoted band, or null when the posting quotes a single figure.</summary>
    [DisplayName("Compensation (high)")]
    public decimal? CompValueMax { get; internal set; }

    [Required]
    public bool IsTelehealth { get; internal set; }

    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    [LocalDateTimeRange]
    public LocalDateTime PostedDate { get; internal set; }

    [Required]
    public int PostedDaysAgo { get; internal set; }

    [Required]
    public bool Featured { get; internal set; }

    [Required]
    public bool Hot { get; internal set; }

    [Required]
    public int OpenPositions { get; internal set; }

    /// <summary>
    /// Where the posting is pinned, when it could be geocoded. Published so a results page can put
    /// a card on a map and so a radius-filtered client can show a distance without asking again —
    /// it is derived from the posting's own address, so it gives nothing away that the address
    /// does not.
    /// </summary>
    public double? Latitude { get; internal set; }

    public double? Longitude { get; internal set; }

    /// <summary>The five-digit FIPS code of the county the posting's ZIP is in; null when it has no known ZIP.</summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.CountyFips)]
    public string? CountyFips { get; internal set; }

    /// <summary>The county's name ("Harris County"), filled by the public reads; null when <see cref="CountyFips"/> is.</summary>
    [MaxLength(DbEntity.CountyProfile.MaxLengthValues.Name)]
    public string? CountyName { get; internal set; }

    /// <summary>
    /// True when HRSA has a live GEOGRAPHIC primary care shortage-area designation in the posting's county (the whole county or
    /// parts of it; see <see cref="PrimaryCareShortageCoverage"/>). Population-group and facility designations do not count. Public data about the
    /// county, not a statement about the facility; the website words it that way. False is "no designation found", also
    /// when the posting's county is not known.
    /// </summary>
    [Required]
    public bool InPrimaryCareShortageArea { get; internal set; }

    /// <summary>The county's highest geographic primary care HPSA score (0-26, higher is worse); null when not designated or published without a score.</summary>
    public int? PrimaryCareShortageScore { get; internal set; }

    /// <summary>Whole when the geographic designation is the whole county, Partial when only parts of it are; null when not in a shortage area.</summary>
    [EnumDataType(typeof(ShortageCoverageConstants))]
    public ShortageCoverageConstants? PrimaryCareShortageCoverage { get; internal set; }

    /// <summary>
    /// The publishing status. Always <see cref="JobStatusConstants.Published"/> on a public read —
    /// it is on the list model for the facility's own board, which is the only caller that sees
    /// anything else.
    /// </summary>
    [Required]
    [EnumDataType(typeof(JobStatusConstants))]
    public JobStatusConstants Status { get; internal set; }

    /// <summary>
    /// How many clinicians have applied. Null on a public read: an applicant count is the
    /// facility's number, and showing a clinician that forty people are ahead of them is neither
    /// useful nor kind.
    /// </summary>
    public int? ApplicationCount { get; internal set; }

    /// <summary>Null on a public read, for the same reason as <see cref="ApplicationCount"/>.</summary>
    public int? ViewCount { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Title;
}
