namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One interview round on a <see cref="JobApplication"/>. A pipeline can hold several rounds for
/// the same application — <see cref="Round"/> is 1-based and there is deliberately no unique index
/// on <see cref="JobApplicationId"/>.
/// </summary>
/// <remarks>
/// <para>
/// The facility proposes times as <see cref="InterviewSlot"/> rows and the clinician picks one,
/// which stamps <see cref="ScheduledStart"/> and moves <see cref="Status"/> to
/// <see cref="InterviewStatusConstants.Confirmed"/>. Only the clinician may select; only the facility may
/// propose, reschedule, cancel or record an outcome.
/// </para>
/// <para>
/// A declined or cancelled round is kept rather than deleted, for the same reason
/// <c>JobApplication.IsArchived</c> does not collapse into the status: "we offered three times in
/// March and they declined all three" is exactly the part worth knowing the next time this person
/// applies.
/// </para>
/// </remarks>
public class Interview : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Location = 300;
        public const int MeetingUrl = 500;
        public const int FacilityNote = 4000;
        public const int ClinicianNote = 2000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed(name: "InterviewJobApplicationId", columnIndex: 0)]
    // Rounds are read in order for one application, and never any other way.
    [Indexed(name: "InterviewJobApplicationIdRound", columnIndex: 0)]
    public Guid JobApplicationId { get; set; }

    [Required]
    [Indexed(name: "InterviewJobApplicationIdRound", columnIndex: 1)]
    public int Round { get; set; } = 1;

    [Required]
    [EnumConstraint(typeof(InterviewModeConstants))]
    public InterviewModeConstants Mode { get; set; }

    [Required]
    [Indexed(name: "InterviewStatus", columnIndex: 0)]
    // The facility calendar: "everything confirmed and coming up". Status leads because the
    // vast majority of rows are in a terminal state within a fortnight.
    [Indexed(name: "InterviewStatusScheduledStart", columnIndex: 0)]
    [EnumConstraint(typeof(InterviewStatusConstants))]
    public InterviewStatusConstants Status { get; set; } = InterviewStatusConstants.Proposed;

    /// <summary>Null until the clinician selects a slot.</summary>
    [Indexed(name: "InterviewStatusScheduledStart", columnIndex: 1)]
    public DateTime? ScheduledStart { get; set; }

    public int? DurationMinutes { get; set; }

    [MaxLength(MaxLengthValues.Location)]
    public string? Location { get; set; }

    [MaxLength(MaxLengthValues.MeetingUrl)]
    public string? MeetingUrl { get; set; }

    /// <summary>
    /// The facility's private note. Never mapped onto a clinician-facing model — see the mappers
    /// in <c>Features/Interview/Utilities/Extensions.cs</c>, which is the only place that decision
    /// is made.
    /// </summary>
    [MaxLength(MaxLengthValues.FacilityNote)]
    public string? FacilityNote { get; set; }

    /// <summary>The clinician's note back, e.g. the reason they declined.</summary>
    [MaxLength(MaxLengthValues.ClinicianNote)]
    public string? ClinicianNote { get; set; }

    [Indexed]
    public Guid? CreatedByFacilityUserId { get; set; }

    [Required]
    public DateTime StatusChangedTimestamp { get; set; }

    // Navigation properties
    public virtual JobApplication JobApplication { get; set; }
    public virtual FacilityUser? CreatedByFacilityUser { get; set; }
    public virtual List<InterviewSlot> SlotList { get; set; } = [];
}
