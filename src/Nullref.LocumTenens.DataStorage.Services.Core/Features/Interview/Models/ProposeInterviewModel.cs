using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// Request body for proposing an interview. The application id comes from the route and the
/// facility from the caller's token, so this carries only what the facility user decided.
/// </summary>
public class ProposeInterviewModel : IValidatableObject, IModel
{
    /// <summary>Fewest times worth offering — a single "proposed slot" is an appointment, not a choice.</summary>
    public const int MinSlots = 2;

    /// <summary>Most times worth offering; past five a clinician is picking from a calendar, not a shortlist.</summary>
    public const int MaxSlots = 5;

    [Required]
    [EnumDataType(typeof(InterviewModeConstants))]
    public InterviewModeConstants Mode { get; set; }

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

/// <summary>One time the facility is offering.</summary>
public class InterviewSlotRequestModel : IValidatableObject
{
    [Required]
    [LocalDateTimeRange]
    public LocalDateTime ProposedStart { get; set; }

    [Required]
    [Range(5, 480)]
    public int DurationMinutes { get; set; } = 30;

    IEnumerable<ValidationResult> IValidatableObject.Validate(ValidationContext validationContext) => [];
}

/// <summary>
/// The slot rules the propose and reschedule bodies share, written once so a reschedule cannot
/// quietly accept a shape the first proposal refused.
/// </summary>
internal static class InterviewWriteRules
{
    public static IEnumerable<ValidationResult> ValidateSlots(List<InterviewSlotRequestModel>? slots)
    {
        var count = slots?.Count ?? 0;

        if (count < ProposeInterviewModel.MinSlots || count > ProposeInterviewModel.MaxSlots)
        {
            yield return new ValidationResult(
                $"Offer between {ProposeInterviewModel.MinSlots} and {ProposeInterviewModel.MaxSlots} times.",
                [nameof(ProposeInterviewModel.Slots)]);
            yield break;
        }

        var now = LocalDateTime.FromDateTime(DateTime.UtcNow);

        if (slots!.Any(x => x.ProposedStart < now))
            yield return new ValidationResult(
                "An interview cannot be proposed for a time that has already passed.",
                [nameof(ProposeInterviewModel.Slots)]);

        if (slots.Select(x => x.ProposedStart).Distinct().Count() != slots.Count)
            yield return new ValidationResult(
                "The proposed times have to be different from each other.",
                [nameof(ProposeInterviewModel.Slots)]);
    }
}
