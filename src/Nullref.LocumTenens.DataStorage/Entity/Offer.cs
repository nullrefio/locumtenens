namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A facility's offer on a <see cref="JobApplication"/>. An application can carry more than one
/// over its life — a revised offer is a new row, and accepting one rescinds every other
/// <see cref="OfferStatusConstants.Extended"/> offer on the same application.
/// </summary>
/// <remarks>
/// <para>
/// <see cref="CompValue"/> is a single figure with a <see cref="CompUnit"/> rather than the
/// <c>Job.CompValue</c>/<c>CompValueMax</c> band: a posting advertises a range, an offer names a
/// number. The unit is carried on the offer rather than read off the job because the two can
/// legitimately differ — a posting quoted per week can be offered as an annual salary when the
/// placement converts to permanent.
/// </para>
/// <para>
/// An offer past <see cref="ExpiresOn"/> reads as <see cref="OfferStatusConstants.Expired"/> whether or not
/// anything has written <see cref="Status"/>. There is no scheduler in this solution, so
/// <c>OfferService</c> computes that on read rather than relying on a sweeper that does not exist.
/// </para>
/// </remarks>
public class Offer : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Terms = 4000;
        public const int ClinicianResponseNote = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "OfferJobApplicationId", columnIndex: 0)]
    // An application's offers, newest first — and no unique index, because a revised offer is
    // a new row rather than an edit.
    [Indexed(name: "OfferJobApplicationIdStatus", columnIndex: 0)]
    public Guid JobApplicationId { get; set; }

    [Required]
    [Indexed(name: "OfferStatus", columnIndex: 0)]
    [Indexed(name: "OfferJobApplicationIdStatus", columnIndex: 1)]
    // The expiry sweep, such as it is: OfferService computes expiry on read, and this is what
    // makes "everything extended that has run out" cheap when something finally does sweep.
    [Indexed(name: "OfferStatusExpiresOn", columnIndex: 0)]
    [EnumConstraint(typeof(OfferStatusConstants))]
    public OfferStatusConstants Status { get; set; } = OfferStatusConstants.Draft;

    [Required]
    public decimal CompValue { get; set; }

    [Required]
    [EnumConstraint(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; } = CompUnitConstants.Week;

    [Required]
    public DateTime StartDate { get; set; }

    public int? DurationWeeks { get; set; }

    /// <summary>Free text, matching <see cref="Job.HoursPerWeek"/> — "40", "36-44", "Flexible".</summary>
    [MaxLength(Job.MaxLengthValues.HoursPerWeek)]
    public string? HoursPerWeek { get; set; }

    /// <summary>When the offer lapses if the clinician has not answered.</summary>
    [Indexed(name: "OfferStatusExpiresOn", columnIndex: 1)]
    public DateTime? ExpiresOn { get; set; }

    [MaxLength(MaxLengthValues.Terms)]
    public string? Terms { get; set; }

    [MaxLength(MaxLengthValues.ClinicianResponseNote)]
    public string? ClinicianResponseNote { get; set; }

    /// <summary>Stamped when the offer leaves <see cref="OfferStatusConstants.Draft"/>.</summary>
    public DateTime? ExtendedTimestamp { get; set; }

    public DateTime? RespondedTimestamp { get; set; }

    [Indexed]
    public Guid? CreatedByFacilityUserId { get; set; }

    [Required]
    public DateTime StatusChangedTimestamp { get; set; }

    // Navigation properties
    public virtual JobApplication JobApplication { get; set; }
    public virtual FacilityUser? CreatedByFacilityUser { get; set; }
}
