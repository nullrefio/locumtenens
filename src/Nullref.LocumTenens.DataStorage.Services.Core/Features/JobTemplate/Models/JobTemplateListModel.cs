using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

/// <summary>
/// One row of the facility's template list — enough to pick a template from, and nothing more.
/// </summary>
/// <remarks>
/// The list is sorted newest-first by default and by <see cref="UseCount"/> when a facility wants
/// "the ones we actually use" at the top, which is why both carry <c>[Sortable]</c>. Free text
/// matches the internal <see cref="Name"/> as well as the public <see cref="Title"/>: a recruiter
/// looking for "nights CRNA" is searching their own shelf labels, not the headline a clinician
/// would read.
/// </remarks>
[ReadOnly(true)]
public class JobTemplateListModel : AbstractValidatableModel, IModel
{
    [Required]
    [Sortable(AppendLast = true, MappedField = nameof(DbEntity.JobTemplate.Id))]
    public Guid JobTemplateId { get; internal set; }

    [Required]
    public Guid FacilityId { get; internal set; }

    [Required]
    [Searchable]
    [Sortable]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Name)]
    public string Name { get; internal set; }

    [Required]
    [Searchable]
    [Sortable]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Title)]
    public string Title { get; internal set; }

    [Searchable]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Summary)]
    public string? Summary { get; internal set; }

    [Required]
    public Guid DisciplineId { get; internal set; }

    [Required]
    [Sortable(MappedField = nameof(DbEntity.Discipline.Name), MappedEntity = nameof(DbEntity.Discipline))]
    [MaxLength(DbEntity.Discipline.MaxLengthValues.Name)]
    public string Discipline { get; internal set; }

    [Required]
    public Guid SpecialtyId { get; internal set; }

    [Required]
    [Sortable(MappedField = nameof(DbEntity.Specialty.Name), MappedEntity = nameof(DbEntity.Specialty))]
    [MaxLength(DbEntity.Specialty.MaxLengthValues.Name)]
    public string Specialty { get; internal set; }

    [Required]
    public Guid JobTypeId { get; internal set; }

    [Required]
    [DisplayName("Job Type")]
    [MaxLength(DbEntity.JobType.MaxLengthValues.Name)]
    public string JobType { get; internal set; }

    public Guid? StateId { get; internal set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Abbr)]
    public string? StateAbbr { get; internal set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.City)]
    public string? City { get; internal set; }

    public int? DurationWeeks { get; internal set; }

    [Required]
    [DisplayName("Compensation Unit")]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    [DisplayName("Rate From")]
    public decimal? CompValue { get; internal set; }

    [DisplayName("Rate To")]
    public decimal? CompValueMax { get; internal set; }

    [Required]
    [Sortable]
    public int UseCount { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? LastUsedTimestamp { get; internal set; }

    [Required]
    [Sortable(IsDefault = true, IsDefaultAsc = false)]
    [LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => Name;
}
