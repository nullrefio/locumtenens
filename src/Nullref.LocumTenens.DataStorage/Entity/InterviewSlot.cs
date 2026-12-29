namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One time the facility offered for an <see cref="Interview"/>. The facility proposes two to
/// five; the clinician selects exactly one, which sets <see cref="IsSelected"/> here and stamps
/// <see cref="Interview.ScheduledStart"/>.
/// </summary>
/// <remarks>
/// The unselected rows stay, so "these were the times you were offered" survives a reschedule. A
/// reschedule adds a fresh set rather than editing the old one, which is why nothing here is
/// unique on <see cref="InterviewId"/>.
/// </remarks>
public class InterviewSlot : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "InterviewSlotInterviewId", columnIndex: 0)]
    [Indexed(name: "InterviewSlotInterviewIdProposedStart", columnIndex: 0)]
    public Guid InterviewId { get; set; }

    [Required]
    [Indexed(name: "InterviewSlotInterviewIdProposedStart", columnIndex: 1)]
    public DateTime ProposedStart { get; set; }

    [Required]
    public int DurationMinutes { get; set; }

    [Required]
    public bool IsSelected { get; set; }

    // Navigation properties
    public virtual Interview Interview { get; set; }
}
