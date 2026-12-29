using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;

/// <summary>
/// One offer on an application, as the facility sees it.
/// </summary>
/// <remarks>
/// <see cref="Status"/> is the <b>effective</b> status. An offer past its <see cref="ExpiresOn"/>
/// reads as <see cref="OfferStatusConstants.Expired"/> whether or not anything has written the
/// column — there is no scheduler in this solution, and an offer that ran out on Friday must not
/// still say "Extended" on Monday. <see cref="RecordedStatus"/> is what is actually stored, for
/// the one caller that needs to tell the difference.
/// </remarks>
[ReadOnly(true)]
public class OfferModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values composed from several columns (a display name is first + last).</summary>
    public readonly struct MaxLengthValues
    {
        public const int ClinicianName = 250;
    }

    [Required]
    public Guid OfferId { get; internal set; }

    [Required]
    public Guid ApplicationId { get; internal set; }

    [Required]
    public Guid JobId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.ReferenceId)]
    public string JobReferenceId { get; internal set; }

    [Required]
    [MaxLength(DbEntity.Job.MaxLengthValues.Title)]
    public string JobTitle { get; internal set; }

    [Required]
    public Guid ClinicianId { get; internal set; }

    [Required]
    [MaxLength(MaxLengthValues.ClinicianName)]
    public string ClinicianName { get; internal set; }

    [Required]
    [EnumDataType(typeof(OfferStatusConstants))]
    public OfferStatusConstants Status { get; internal set; }

    /// <summary>The stored column, before the expiry rule above is applied to it.</summary>
    [Required]
    [EnumDataType(typeof(OfferStatusConstants))]
    public OfferStatusConstants RecordedStatus { get; internal set; }

    /// <summary>
    /// A single figure, not a band — a posting advertises a range in
    /// <c>Job.CompValue</c>/<c>CompValueMax</c>, an offer names a number.
    /// </summary>
    [Required]
    public decimal CompValue { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime StartDate { get; internal set; }

    public int? DurationWeeks { get; internal set; }

    /// <summary>Free text, matching the posting's own <c>HoursPerWeek</c> — "40", "36-44", "Flexible".</summary>
    [MaxLength(DbEntity.Job.MaxLengthValues.HoursPerWeek)]
    public string? HoursPerWeek { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ExpiresOn { get; internal set; }

    [MaxLength(DbEntity.Offer.MaxLengthValues.Terms)]
    public string? Terms { get; internal set; }

    [MaxLength(DbEntity.Offer.MaxLengthValues.ClinicianResponseNote)]
    public string? ClinicianResponseNote { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ExtendedTimestamp { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? RespondedTimestamp { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime StatusChangedTimestamp { get; internal set; }

    [Required]
    [DisplayName("Created")]
    [LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ClinicianName} — {CompValue:0.##}/{CompUnit} ({Status})";
}
