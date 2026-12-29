using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Offer.Models;

/// <summary>
/// One offer as the clinician sees it. A <see cref="OfferStatusConstants.Draft"/> offer never
/// reaches this model at all — the clinician's reads exclude drafts, so an offer the facility is
/// still writing is invisible rather than merely unactionable.
/// </summary>
[ReadOnly(true)]
public class ClinicianOfferModel : AbstractValidatableModel, IModel
{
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
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    [Required]
    [EnumDataType(typeof(OfferStatusConstants))]
    public OfferStatusConstants Status { get; internal set; }

    [Required]
    public decimal CompValue { get; internal set; }

    [Required]
    [EnumDataType(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime StartDate { get; internal set; }

    public int? DurationWeeks { get; internal set; }

    [MaxLength(DbEntity.Job.MaxLengthValues.HoursPerWeek)]
    public string? HoursPerWeek { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ExpiresOn { get; internal set; }

    /// <summary>True while the offer is live and the clinician has not answered it.</summary>
    [Required]
    public bool AwaitingResponse { get; internal set; }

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

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{JobTitle} — {CompValue:0.##}/{CompUnit} ({Status})";
}
