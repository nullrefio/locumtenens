namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// A job a <see cref="Clinician"/> has saved for later. One row per (clinician, job) pair — the
/// unique index in <c>SavedJobConfiguration</c> makes saving the same job twice impossible, and
/// unsaving is a plain row delete.
/// </summary>
public class SavedJob : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid ClinicianId { get; set; }

    [Required]
    public Guid JobId { get; set; }

    // Navigation properties
    public virtual Clinician Clinician { get; set; }
    public virtual Job Job { get; set; }
}
