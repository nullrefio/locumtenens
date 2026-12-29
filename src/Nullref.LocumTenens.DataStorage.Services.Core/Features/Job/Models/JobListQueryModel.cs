using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Models;

/// <summary>
/// Every filter the job search offers. All optional — omitting all of them returns the whole
/// active catalog, newest first.
/// </summary>
/// <remarks>
/// The list filters are <c>List&lt;Guid&gt;</c> and bind from <b>repeated query-string keys</b>
/// (<c>?stateFilter=a&amp;stateFilter=b</c>), not comma-joined strings. A client that joins them
/// gets a silent empty filter rather than an error, which is the kind of bug that only shows up
/// the first time someone ticks two boxes.
/// </remarks>
public class JobListQueryModel : PagingCriteriaModel, IValidatableObject
{
    /// <summary>
    /// The furthest a radius search may reach. Past this it stops being a location filter and
    /// starts being a slow way of asking for the whole catalog.
    /// </summary>
    public const double MaxRadiusMiles = 500d;

    /// <summary>
    /// The radius applied when <see cref="City"/> geocodes but the caller named no distance —
    /// somebody who typed a city wants jobs near it, and 50 miles is the commute most staffing
    /// sites assume.
    /// </summary>
    public const double DefaultCityRadiusMiles = 50d;

    public List<Guid>? DisciplineFilter { get; set; }
    public List<Guid>? SpecialtyFilter { get; set; }
    public List<Guid>? StateFilter { get; set; }
    public List<Guid>? RegionFilter { get; set; }
    public List<Guid>? JobTypeFilter { get; set; }
    public List<Guid>? FacilityFilter { get; set; }

    /// <summary>
    /// Only the owning facility's own list honors this — see <c>JobService.GetMine</c>.
    /// The public search is hard-wired to <see cref="JobStatusConstants.Published"/> and ignores it,
    /// because a client that could ask for drafts would be a client that could read them.
    /// </summary>
    public List<JobStatusConstants>? StatusFilter { get; set; }

    /// <summary>
    /// Free text: a city name, a "city, state" pair, or a ZIP code. <c>JobService</c> tries to
    /// geocode it first and turns a hit into a <see cref="RadiusMiles"/> search around the
    /// resulting point; a miss is left alone and matched as a substring against the city column.
    /// A clinician searching "62701" wants jobs <i>near</i> Springfield, not jobs whose city column
    /// happens to contain those digits — but a typo should still return something.
    /// </summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.City)]
    public string? City { get; set; }

    /// <summary>
    /// Center of the mile-radius facet. <see cref="Latitude"/>, <see cref="Longitude"/> and
    /// <see cref="RadiusMiles"/> are one filter: supply all three or none. A caller that supplies
    /// coordinates outright beats <see cref="City"/> — direct coordinates always win, because a
    /// map pin is not ambiguous and a place name is.
    /// </summary>
    public double? Latitude { get; set; }

    public double? Longitude { get; set; }

    public double? RadiusMiles { get; set; }

    /// <summary>
    /// True once there is something to search a radius around — either coordinates the caller gave
    /// or a <see cref="City"/> that <c>JobService</c> has resolved into them.
    /// </summary>
    public bool HasRadius => Latitude is not null && Longitude is not null && RadiusMiles is not null;

    /// <summary>
    /// The pay range, in <see cref="CompUnitFilter"/>s. The website only sends these once a unit
    /// has been chosen, because comparing a $50 hourly rate with a $50,000 salary on one numeric
    /// range is meaningless — see <c>DbEntity.CompUnit</c>.
    /// </summary>
    public decimal? CompValueMin { get; set; }
    public decimal? CompValueMax { get; set; }
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants? CompUnitFilter { get; set; }

    public int? DurationWeeksMin { get; set; }
    public int? DurationWeeksMax { get; set; }

    [LocalDateTimeRange]
    public LocalDateTime? StartDateFrom { get; set; }
    [LocalDateTimeRange]
    public LocalDateTime? StartDateTo { get; set; }
    [LocalDateTimeRange]
    public LocalDateTime? EndDateFrom { get; set; }
    [LocalDateTimeRange]
    public LocalDateTime? EndDateTo { get; set; }

    /// <summary>
    /// Filters on when a posting went up rather than when the assignment runs. This is what backs
    /// the "Date Posted: Last 7 Days / Last 30 Days" filter and every saved-search alert, which is
    /// entirely a question of "what appeared since I last looked".
    /// </summary>
    [LocalDateTimeRange]
    public LocalDateTime? PostedDateFrom { get; set; }
    [LocalDateTimeRange]
    public LocalDateTime? PostedDateTo { get; set; }

    public bool? IsFeatured { get; set; }
    public bool? IsHot { get; set; }
    public bool? IsTelehealth { get; set; }

    /// <summary>
    /// True keeps only postings whose county HRSA designates a primary care shortage area. False and null are the same
    /// thing, no filter: "not in a shortage area" is not a search anyone makes, and offering it would imply the data can
    /// vouch for a county's absence from a list it only half covers (a posting with no known ZIP has no county).
    /// </summary>
    public bool? ShortageArea { get; set; }

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
    {
        if (CompValueMin.HasValue || CompValueMax.HasValue)
        {
            if (CompUnitFilter is null)
            {
                yield return new ValidationResult(
                    "A compensation unit is required when filtering on a pay range — an hourly rate and an annual salary are not comparable on one scale.",
                    [nameof(CompUnitFilter)]);
            }
        }

        if (CompValueMin.HasValue && CompValueMax.HasValue && CompValueMin > CompValueMax)
        {
            yield return new ValidationResult(
                "The minimum compensation cannot be greater than the maximum.",
                [nameof(CompValueMin)]);
        }

        if (DurationWeeksMin.HasValue && DurationWeeksMax.HasValue && DurationWeeksMin > DurationWeeksMax)
        {
            yield return new ValidationResult(
                "The minimum duration cannot be greater than the maximum.",
                [nameof(DurationWeeksMin)]);
        }

        // A radius with no center silently returns the unfiltered catalog, and a center with no
        // radius silently returns it too. Both are worse than an error, because the caller believes
        // they filtered.
        var latitudeGiven = Latitude is not null;
        var longitudeGiven = Longitude is not null;
        if (latitudeGiven != longitudeGiven)
        {
            yield return new ValidationResult(
                "Latitude and longitude must be supplied together.",
                [nameof(Latitude), nameof(Longitude)]);
        }

        if (RadiusMiles is not null && !latitudeGiven && string.IsNullOrWhiteSpace(City))
        {
            yield return new ValidationResult(
                "A radius needs something to measure from — supply a latitude and longitude, or a city, ZIP or 'city, state' to geocode.",
                [nameof(RadiusMiles)]);
        }

        if (Latitude is < -90 or > 90)
            yield return new ValidationResult("Latitude must be between -90 and 90.", [nameof(Latitude)]);

        if (Longitude is < -180 or > 180)
            yield return new ValidationResult("Longitude must be between -180 and 180.", [nameof(Longitude)]);

        if (RadiusMiles is <= 0 or > MaxRadiusMiles)
        {
            yield return new ValidationResult(
                $"Radius must be greater than 0 and no more than {MaxRadiusMiles:0} miles.",
                [nameof(RadiusMiles)]);
        }
    }
}
