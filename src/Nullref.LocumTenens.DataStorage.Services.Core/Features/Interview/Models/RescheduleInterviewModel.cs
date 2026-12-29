using System.ComponentModel.DataAnnotations;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// Request body for re-proposing times after a confirmed one fell through. The old slots stay on
/// the record with their <c>IsSelected</c> flag cleared — a reschedule is a new offer of times,
/// not a rewrite of what was offered before.
/// </summary>
public class RescheduleInterviewModel : IValidatableObject, IModel
{
    [EnumDataType(typeof(InterviewModeConstants))]
    public InterviewModeConstants? Mode { get; set; }

    [Range(5, 480)]
    public int? DurationMinutes { get; set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.Location)]
    [AutoTrim]
    public string? Location { get; set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.MeetingUrl)]
    [AutoTrim]
    public string? MeetingUrl { get; set; }

    [MaxLength(DbEntity.Interview.MaxLengthValues.FacilityNote)]
    [AutoTrim]
    public string? FacilityNote { get; set; }

    [Required]
    public List<InterviewSlotRequestModel> Slots { get; set; } = [];

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext)
        => InterviewWriteRules.ValidateSlots(Slots);
}
