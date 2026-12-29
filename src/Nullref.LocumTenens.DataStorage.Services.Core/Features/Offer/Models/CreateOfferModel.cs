using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;

/// <summary>
/// Request body for drafting an offer. The application id comes from the route and the facility
/// from the caller's token; a new offer always lands as <see cref="OfferStatusConstants.Draft"/>
/// and reaches the clinician only through <c>OfferService.Extend</c>, so there is deliberately no
/// "create and send" flag — sending is a second, deliberate act.
/// </summary>
public class CreateOfferModel : IValidatableObject, IModel
{
    [Required]
    [Range(0.01, 5_000_000)]
    public decimal CompValue { get; set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; } = CompUnitConstants.Week;

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime StartDate { get; set; }

    [Range(1, 260)]
    public int? DurationWeeks { get; set; }

    /// <summary>
    /// Free text rather than a number, matching <c>Job.HoursPerWeek</c>: an assignment quoted as
    /// "36-44" or "Flexible" is the normal case on a locums posting, and an offer that could only
    /// say "40" would force the recruiter to write the real answer into <see cref="Terms"/>.
    /// </summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.HoursPerWeek)]
    [AutoTrim]
    public string? HoursPerWeek { get; set; }

    /// <summary>When the offer lapses if the clinician has not answered. Optional; without it the offer stands.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? ExpiresOn { get; set; }

    [MaxLength(DbEntity.Offer.MaxLengthValues.Terms)]
    [AutoTrim]
    public string? Terms { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (ExpiresOn is not null && ExpiresOn >= StartDate)
            yield return new ValidationResult(
                "An offer cannot expire on or after the date the assignment starts.",
                [nameof(ExpiresOn)]);

        if (ExpiresOn is not null && ExpiresOn < LocalDateTime.FromDateTime(DateTime.UtcNow))
            yield return new ValidationResult(
                "The expiry date cannot be in the past.",
                [nameof(ExpiresOn)]);
    }
}
