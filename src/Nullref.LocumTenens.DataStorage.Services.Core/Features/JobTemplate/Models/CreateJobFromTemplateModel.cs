using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.JobTemplate.Models;

/// <summary>
/// What a posting adds to a template. Everything except <see cref="StartDate"/> is an override:
/// null means "take the template's value", which is what makes a template worth having.
/// </summary>
/// <remarks>
/// <para>
/// There are no latitude/longitude fields, and there never will be. A posting's coordinates are
/// derived by <c>JobService</c> from <see cref="Zip"/>, falling back to <see cref="City"/> plus the
/// state's abbreviation — a write model that could set them directly is a write model that can pin
/// a job in the wrong state.
/// </para>
/// <para>
/// Two values a posting cannot do without — the state it is in and the rate it pays — are optional
/// on a template. Whether this request has to supply them therefore depends on the template it is
/// being applied to, which is what <see cref="ApplyTemplateDefaults"/> is for: the service fills in
/// the template's own values before calling <c>Validate()</c>, so the rule produces ordinary
/// field-level errors alongside every other rule here instead of a hand-thrown exception in the
/// service.
/// </para>
/// </remarks>
public class CreateJobFromTemplateModel : IValidatableObject, IModel
{
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    [AutoTrim]
    public string? Title { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Summary)]
    [AutoTrim]
    public string? Summary { get; set; }

    /// <summary>
    /// Required when the template does not carry a state of its own — see the class remarks.
    /// </summary>
    public Guid? StateId { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.City)]
    [AutoTrim]
    public string? City { get; set; }

    /// <summary>
    /// Passed straight through to <c>CreateJobModel.Zip</c>, which is the only thing a posting's
    /// coordinates are resolved from. Falls back to the template's ZIP when omitted.
    /// </summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.Zip)]
    [AutoTrim]
    public string? Zip { get; set; }

    /// <summary>The one thing a template can never carry — every run of an assignment has its own.</summary>
    [Required]
    [LocalDateRange]
    public LocalDate StartDate { get; set; }

    /// <summary>Null on an open-ended or permanent posting.</summary>
    [LocalDateRange]
    public LocalDate? EndDate { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Setting)]
    [AutoTrim]
    public string? Setting { get; set; }

    /// <summary>
    /// Zero means open-ended, not invalid: a permanent placement has no contract length. Falls back
    /// to the template's value, and to zero when neither says.
    /// </summary>
    [Range(0, 260)]
    public int? DurationWeeks { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.HoursPerWeek)]
    [AutoTrim]
    public string? HoursPerWeek { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Shift)]
    [AutoTrim]
    public string? Shift { get; set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.Call)]
    [AutoTrim]
    public string? Call { get; set; }

    /// <summary>
    /// Overriding the unit without the rate is allowed on purpose — a template quoted per week can
    /// be posted as an annual salary when the same role converts to permanent.
    /// </summary>
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants? CompUnit { get; set; }

    /// <summary>
    /// Required when the template does not set a rate — see the class remarks. A posting quoting
    /// nothing is worse than no posting.
    /// </summary>
    [Range(0, 5_000_000)]
    public decimal? CompValue { get; set; }

    [Range(0, 5_000_000)]
    public decimal? CompValueMax { get; set; }

    public bool? IsTelehealth { get; set; }

    public bool? IsBoardCertificationRequired { get; set; }

    [Range(1, int.MaxValue)]
    [Required]
    public int OpenPositions { get; set; } = 1;

    [Required]
    public bool IsFeatured { get; set; }

    [Required]
    public bool IsHot { get; set; }

    /// <summary>
    /// Publish straight away instead of landing the new posting in
    /// <see cref="JobStatusConstants.Draft"/>. Defaults to false: creating a job from a template is
    /// usually the start of writing one, not the end of it.
    /// </summary>
    [Required]
    public bool PublishImmediately { get; set; }

    /// <summary>
    /// The template's own state and rate, copied in by <c>JobTemplateService</c> before validation
    /// runs. They are not part of the request body and no client can set them.
    /// </summary>
    internal Guid? TemplateStateId { get; private set; }

    internal decimal? TemplateCompValue { get; private set; }

    /// <summary>
    /// Tells the request which template it is about to be applied to, so the rules that depend on
    /// the pair rather than on the request alone can be checked with the rest of them. Call this
    /// before <c>Validate()</c>.
    /// </summary>
    public void ApplyTemplateDefaults(Guid? templateStateId, decimal? templateCompValue)
    {
        TemplateStateId = templateStateId;
        TemplateCompValue = templateCompValue;
    }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (EndDate.HasValue && EndDate.Value < StartDate)
        {
            yield return new ValidationResult(
                "The end date cannot be before the start date.",
                [nameof(EndDate)]);
        }

        if (StateId is null && TemplateStateId is null)
        {
            yield return new ValidationResult(
                "This template does not say which state its postings are in, so the request has to.",
                [nameof(StateId)]);
        }

        if (CompValue is null && TemplateCompValue is null)
        {
            yield return new ValidationResult(
                "This template does not set a rate, so the request has to.",
                [nameof(CompValue)]);
        }

        // The band is compared against whichever rate will actually reach the posting, not only
        // against one the caller typed — overriding the maximum alone is a normal thing to do.
        var effectiveCompValue = CompValue ?? TemplateCompValue;

        if (CompValueMax.HasValue && effectiveCompValue.HasValue && CompValueMax.Value < effectiveCompValue.Value)
        {
            yield return new ValidationResult(
                "The top of the rate range cannot be below the bottom.",
                [nameof(CompValueMax)]);
        }
    }
}
