using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// One interview round as the facility sees it: the round, the times proposed and confirmed, and
/// the facility's own private note.
/// </summary>
/// <remarks>
/// <see cref="FacilityNote"/> is the reason there are two interview models rather than one.
/// <see cref="ClinicianInterviewModel"/> maps a different shape for exactly that column; unify
/// them and the private note leaks to the person it is about.
/// </remarks>
[ReadOnly(true)]
public class InterviewModel : AbstractValidatableModel, IModel
{
    /// <summary>Caps for values composed from several columns (a display name is first + last).</summary>
    public readonly struct MaxLengthValues
    {
        public const int ClinicianName = 250;
    }

    [Required]
    public Guid InterviewId { get; internal set; }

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
    public int Round { get; internal set; }

    [Required]
    [EnumDataType(typeof(InterviewModeConstants))]
    public InterviewModeConstants Mode { get; internal set; }

    [Required]
    [EnumDataType(typeof(InterviewStatusConstants))]
    public InterviewStatusConstants Status { get; internal set; }

    /// <summary>Null until the clinician picks a slot — only they can.</summary>
    [LocalDateTimeRange]
    public LocalDateTime? ScheduledStart { get; internal set; }

    public int? DurationMinutes { get; internal set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.Location)]
    public string? Location { get; internal set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.MeetingUrl)]
    public string? MeetingUrl { get; internal set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.FacilityNote)]
    public string? FacilityNote { get; internal set; }

    /// <summary>What the clinician wrote back — most often why they declined.</summary>
    [MaxLength(DbEntity.Interview.MaxLengthValues.ClinicianNote)]
    public string? ClinicianNote { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime StatusChangedTimestamp { get; internal set; }

    [Required]
    [DisplayName("Proposed")]
    [LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [Required]
    public List<InterviewSlotModel> Slots { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"Round {Round} — {ClinicianName} ({Status})";
}
