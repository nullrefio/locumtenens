using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

/// <summary>
/// Update request body for a posting skeleton. Same shape as <see cref="CreateJobTemplateModel"/>
/// and, like every other update model in this layer, a replacement rather than a patch: a field
/// left out is a field cleared, so a client that sends half a template gets half a template.
/// </summary>
/// <remarks>
/// Editing a template never rewrites a posting already created from it. Nothing links the two rows
/// — see <c>JobTemplateService.CreateJobFromTemplate</c> — which is what lets a facility correct a
/// template without silently rewriting live jobs a clinician may already have applied to.
/// </remarks>
public class UpdateJobTemplateModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Name)]
    [AutoTrim]
    public string Name { get; set; }

    [Required]
    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Title)]
    [AutoTrim]
    public string Title { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Summary)]
    [AutoTrim]
    public string? Summary { get; set; }

    [Required]
    public Guid DisciplineId { get; set; }

    [Required]
    public Guid SpecialtyId { get; set; }

    [Required]
    public Guid JobTypeId { get; set; }

    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Zip)]
    [AutoTrim]
    public string? Zip { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Setting)]
    [AutoTrim]
    public string? Setting { get; set; }

    [Range(0, 260)]
    public int? DurationWeeks { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.HoursPerWeek)]
    [AutoTrim]
    public string? HoursPerWeek { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Shift)]
    [AutoTrim]
    public string? Shift { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Call)]
    [AutoTrim]
    public string? Call { get; set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; } = CompUnitConstants.Week;

    [Range(0, 5_000_000)]
    public decimal? CompValue { get; set; }

    [Range(0, 5_000_000)]
    public decimal? CompValueMax { get; set; }

    [Required]
    public bool IsTelehealth { get; set; }

    [Required]
    public bool IsBoardCertificationRequired { get; set; } = true;

    public List<string> Requirements { get; set; } = [];

    public List<string> Description { get; set; } = [];

    public List<string> Highlights { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
        => JobTemplateWriteRules.Validate(CompValue, CompValueMax);
}
