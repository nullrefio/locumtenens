using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

/// <summary>
/// Create request body for a facility's posting skeleton. Note the absence of a
/// <c>FacilityId</c>: the owning facility is resolved from the caller's bearer token, never taken
/// from the body — the same rule <c>CreateJobModel</c> follows.
/// </summary>
/// <remarks>
/// The located and priced fields are nullable here as they are on the table, and that is the whole
/// point of a template: it is written once and postings are created from it many times, each
/// supplying its own start date and whatever else that run of the assignment changes.
/// <see cref="CreateJobFromTemplateModel"/> is where a value the posting cannot do without becomes
/// a required override.
/// </remarks>
public class CreateJobTemplateModel : IValidatableObject, IModel
{
    /// <summary>The facility's own shelf label, e.g. "Nights — CRNA, 13 week". Never shown to a clinician.</summary>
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

    /// <summary>
    /// Optional, unlike a posting's. A facility that staffs the same role at four sites keeps one
    /// template and lets each posting say where it is.
    /// </summary>
    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    /// <summary>
    /// A default ZIP for postings made from this template. Nothing shows it to a clinician — it is
    /// carried so <c>JobService</c> can geocode a new posting without the facility retyping it.
    /// </summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.Zip)]
    [AutoTrim]
    public string? Zip { get; set; }

    [MaxLength(DbEntity.JobTemplate.MaxLengthValues.Setting)]
    [AutoTrim]
    public string? Setting { get; set; }

    /// <summary>Zero means open-ended rather than invalid — a permanent placement has no contract length.</summary>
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

/// <summary>The one range rule the two template write models share, written once.</summary>
internal static class JobTemplateWriteRules
{
    public static IEnumerable<ValidationResult> Validate(decimal? compValue, decimal? compValueMax)
    {
        if (compValue is not null && compValueMax is not null && compValueMax < compValue)
            yield return new ValidationResult(
                "The top of the rate range cannot be below the bottom.",
                [nameof(CreateJobTemplateModel.CompValueMax)]);

        // A band with no bottom is not a band. The column pair is ordered, and a posting created
        // from a template like this would quote a maximum against a rate nobody set.
        if (compValue is null && compValueMax is not null)
            yield return new ValidationResult(
                "A top of the rate range needs a bottom to go with it.",
                [nameof(CreateJobTemplateModel.CompValue)]);
    }
}
