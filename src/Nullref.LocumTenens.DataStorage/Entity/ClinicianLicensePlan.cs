namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A clinician's saved shortlist of target states: "I want to add Texas for NP by March".
/// Unique on (clinician, target state, discipline). <see cref="Path"/> is the path the planner
/// computed when the entry was saved; it is a snapshot for display, recomputed on read.
/// </summary>
public class ClinicianLicensePlan : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Note = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ClinicianId { get; set; }

    [Required]
    [Indexed]
    public Guid TargetStateId { get; set; }

    [Required]
    [Indexed]
    public Guid DisciplineId { get; set; }

    [Required]
    [EnumConstraint(typeof(LicensePathConstants))]
    public LicensePathConstants Path { get; set; }

    [MaxLength(MaxLengthValues.Note)]
    public string? Note { get; set; }

    public DateTime? TargetDate { get; set; }

    // Navigation properties
    public virtual Clinician Clinician { get; set; }
    public virtual State TargetState { get; set; }
    public virtual Discipline Discipline { get; set; }
}
