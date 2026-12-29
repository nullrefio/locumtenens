using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Models;

/// <summary>
/// The pay calculator's input. Give <b>either</b> an hourly rate or a weekly taxable figure, plus
/// the hours, the weeks and any stipends. Stipends are the clinician's own figures (from the
/// posting or entered by hand); the federal reference is looked up separately when
/// <see cref="UseGsaReference"/> is set and is never added to the pay.
/// </summary>
public class PayCalculatorInputModel : IValidatableObject, IModel
{
    public const int MaxHoursPerWeek = 168;
    public const int MaxWeeks = 104;
    public const decimal MaxAmount = 1_000_000m;

    [Range(0.01, (double)MaxAmount)]
    public decimal? HourlyRate { get; set; }

    [Range(0.01, (double)MaxAmount)]
    public decimal? WeeklyTaxablePay { get; set; }

    [Required]
    [Range(1, MaxHoursPerWeek)]
    public decimal HoursPerWeek { get; set; }

    [Required]
    [Range(1, MaxWeeks)]
    public int Weeks { get; set; }

    [Required]
    [Range(0, (double)MaxAmount)]
    public decimal HousingStipendWeekly { get; set; }

    [Required]
    [Range(0, (double)MaxAmount)]
    public decimal MealsStipendWeekly { get; set; }

    [Required]
    public bool UseGsaReference { get; set; }

    [MaxLength(DbEntity.State.MaxLengthValues.Slug)]
    [AutoTrim]
    public string? StateSlug { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (HourlyRate is null == WeeklyTaxablePay is null)
            yield return new ValidationResult(
                "Give either an hourly rate or a weekly taxable figure, not both and not neither.",
                [nameof(HourlyRate), nameof(WeeklyTaxablePay)]);

        if (UseGsaReference && string.IsNullOrWhiteSpace(StateSlug))
            yield return new ValidationResult(
                "Choose a state to look up the federal per diem for.", [nameof(StateSlug)]);
    }
}
