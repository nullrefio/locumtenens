using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// What a facility user posts. Note the absence of a <c>FacilityId</c>: the owning facility is
/// resolved from the caller's bearer token, never taken from the body — see <c>JobService</c>.
/// </summary>
public class CreateJobModel : IValidatableObject, IModel
{
    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    [AutoTrim]
    public string Title { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Summary)]
    [AutoTrim]
    public string? Summary { get; set; }

    [Required]
    public Guid DisciplineId { get; set; }

    [Required]
    public Guid SpecialtyId { get; set; }

    [Required]
    public Guid JobTypeId { get; set; }

    [Required]
    public Guid StateId { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    /// <summary>
    /// The posting's ZIP code. Never shown to a clinician — it is here so the service can pin the
    /// posting precisely, because a ZIP identifies a spot and a city name identifies a region that
    /// can be forty miles across.
    /// </summary>
    /// <remarks>
    /// There is deliberately no <c>Latitude</c>/<c>Longitude</c> field on this model. A posting's
    /// coordinates are always derived — from this ZIP, falling back to <see cref="City"/> plus the
    /// state's abbreviation — so that a facility cannot put a posting somewhere it is not, by
    /// accident or otherwise, and so that the pin and the address can never disagree.
    /// </remarks>
    [MaxLength(DbEntity.Job.MaxLengthValues.Zip)]
    [AutoTrim]
    public string? Zip { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Setting)]
    [AutoTrim]
    public string? Setting { get; set; }

    [Required]
    [LocalDateRange]
    public LocalDate StartDate { get; set; }

    [LocalDateRange]
    public LocalDate? EndDate { get; set; }

    [Range(0, 260)]
    [Required]
    public int DurationWeeks { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.HoursPerWeek)]
    [AutoTrim]
    public string? HoursPerWeek { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Shift)]
    [AutoTrim]
    public string? Shift { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Call)]
    [AutoTrim]
    public string? Call { get; set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; }

    [Required]
    [Range(0, 5_000_000)]
    public decimal CompValue { get; set; }

    [Range(0, 5_000_000)]
    public decimal? CompValueMax { get; set; }

    [Required]
    public bool IsTelehealth { get; set; }

    [Required]
    public bool IsBoardCertificationRequired { get; set; } = true;

    public List<string> Requirements { get; set; } = [];

    public List<string> Description { get; set; } = [];

    public List<string> Highlights { get; set; } = [];

    /// <summary>How many clinicians this posting can take. "Available Positions" on the job card.</summary>
    [Range(1, 500)]
    [Required]
    public int OpenPositions { get; set; } = 1;

    /// <summary>
    /// Put the posting straight on the board instead of leaving it a
    /// <see cref="JobStatusConstants.Draft"/>. A new posting is a draft by default: the expensive
    /// mistake on a job board is a half-written job going live, not a finished one taking one more
    /// click.
    /// </summary>
    [Required]
    public bool PublishImmediately { get; set; }

    [Required]
    public bool IsFeatured { get; set; }

    [Required]
    public bool IsHot { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EndDate.HasValue && EndDate.Value < StartDate)
        {
            yield return new ValidationResult(
                "The end date cannot be before the start date.",
                [nameof(EndDate)]);
        }

        if (CompValueMax.HasValue && CompValueMax.Value < CompValue)
        {
            yield return new ValidationResult(
                "The top of the pay range cannot be below the bottom.",
                [nameof(CompValueMax)]);
        }
    }
}
