using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// One interview round as the clinician sees it: which job, when it is, and the times still on
/// offer. Deliberately carries no <c>FacilityNote</c> — that column is the facility's private
/// working note and is mapped only onto <see cref="InterviewModel"/>.
/// </summary>
[ReadOnly(true)]
public class ClinicianInterviewModel : AbstractValidatableModel, IModel
{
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
    [MaxLength(DbEntity.Facility.MaxLengthValues.Name)]
    public string Facility { get; internal set; }

    [Required]
    public int Round { get; internal set; }

    [Required]
    [EnumDataType(typeof(InterviewModeConstants))]
    public InterviewModeConstants Mode { get; internal set; }

    [Required]
    [EnumDataType(typeof(InterviewStatusConstants))]
    public InterviewStatusConstants Status { get; internal set; }

    [LocalDateTimeRange]
    public LocalDateTime? ScheduledStart { get; internal set; }

    public int? DurationMinutes { get; internal set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.Location)]
    public string? Location { get; internal set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.MeetingUrl)]
    public string? MeetingUrl { get; internal set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.ClinicianNote)]
    public string? ClinicianNote { get; internal set; }

    /// <summary>True while there is still a choice to make — the badge the clinician portal counts.</summary>
    [Required]
    public bool AwaitingResponse { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime StatusChangedTimestamp { get; internal set; }

    [Required]
    [DisplayName("Invited")]
    [LocalDateTimeRange]
    public LocalDateTime CreatedTimestamp { get; internal set; }

    [Required]
    public List<InterviewSlotModel> Slots { get; internal set; } = [];

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{JobTitle} — round {Round} ({Status})";
}
