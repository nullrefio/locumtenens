using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

/// <summary>
/// A facility's reusable posting skeleton, in full. Deliberately a strict superset of
/// <see cref="JobTemplateListModel"/>, the same way <c>JobModel</c> is of <c>JobListModel</c>, so
/// a client that has a list row never has to re-map when it opens the detail.
/// </summary>
/// <remarks>
/// Every template model is facility-only, which is why <see cref="Zip"/> appears here at all: on a
/// clinician-facing model a ZIP is noise the posting never shows, but the facility typed it and
/// has to be able to see and change it.
/// </remarks>
[ReadOnly(true)]
public class JobTemplateModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid JobTemplateId { get; internal set; }

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    /// <summary>What the facility calls this template in their own list. Never shown to a clinician.</summary>
    [Required]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Summary)]
    public string? Summary { get; internal set; }

    [Required]
    public Guid DisciplineId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string Discipline { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Slug)]
    public string DisciplineSlug { get; internal set; }

    [Required]
    public Guid SpecialtyId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string Specialty { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Slug)]
    public string SpecialtySlug { get; internal set; }

    [Required]
    public Guid JobTypeId { get; internal set; }

    [Required]
    [DisplayName("Job Type")]
    [MaxLength(DbEntity.JobType.MaxLengthValues.Name)]
    public string JobType { get; internal set; }

    /// <summary>
    /// Null on a template a facility reuses across several of its sites — see
    /// <see cref="CreateJobFromTemplateModel.StateId"/>, which then has to supply one.
    /// </summary>
    public Guid? StateId { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Name)]
    public string? State { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? StateAbbr { get; internal set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.City)]
    public string? City { get; internal set; }

    /// <summary>
    /// The default ZIP postings from this template are geocoded against. Facility-facing only —
    /// see the class remarks.
    /// </summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.Zip)]
    public string? Zip { get; internal set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Setting)]
    public string? Setting { get; internal set; }

    public int? DurationWeeks { get; internal set; }

    /// <summary>Free text, matching the posting's — "40", "36-44", "Flexible".</summary>
    [DisplayName("Hours Per Week")]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.HoursPerWeek)]
    public string? HoursPerWeek { get; internal set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Shift)]
    public string? Shift { get; internal set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Call)]
    public string? Call { get; internal set; }

    [Required]
    [DisplayName("Compensation Unit")]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    [DisplayName("Rate From")]
    public decimal? CompValue { get; internal set; }

    [DisplayName("Rate To")]
    public decimal? CompValueMax { get; internal set; }

    [Required]
    public bool IsTelehealth { get; internal set; }

    [Required]
    public bool IsBoardCertificationRequired { get; internal set; }

    [Required]
    public List<string> Requirements { get; internal set; } = [];

    [Required]
    public List<string> Description { get; internal set; } = [];

    [Required]
    public List<string> Highlights { get; internal set; } = [];

    /// <summary>The seat that wrote it. Null once that seat has been deactivated and removed.</summary>
    public Guid? CreatedByFacilityUserId { get; internal set; }

    /// <summary>How many postings have been created from this template. Display only.</summary>
    [Required]
    public int UseCount { get; internal set; }

    /// <summary>Null until the first posting is created from it.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? LastUsedTimestamp { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
