using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using NodaTime;

namespace Nullref.LocumTenens.DataStorage.Services.Core.Features.Interview.Models;

/// <summary>
/// One time the facility offered. The unselected ones are returned alongside the selected one on
/// purpose — "these were the times you were offered" is part of what the application timeline
/// says, and it survives a reschedule.
/// </summary>
[ReadOnly(true)]
public class InterviewSlotModel : AbstractValidatableModel, IModel
{
    [Required]
    public Guid InterviewSlotId { get; internal set; }

    [Required]
    [LocalDateTimeRange]
    public LocalDateTime ProposedStart { get; internal set; }

    [Required]
    public int DurationMinutes { get; internal set; }

    [Required]
    public bool IsSelected { get; internal set; }

    [System.Diagnostics.CodeAnalysis.ExcludeFromCodeCoverage]
    public override string ToString() => $"{ProposedStart} ({DurationMinutes}m){(IsSelected ? " — selected" : string.Empty)}";
}
