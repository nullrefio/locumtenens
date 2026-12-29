namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// Compact × <see cref="Discipline"/> it covers. A compact can cover several disciplines (the
/// Nurse Licensure Compact covers RN and LPN); the join keeps that mapping in one place.
/// </summary>
public class LicensureCompactDiscipline : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    public Guid LicensureCompactId { get; set; }

    [Required]
    [Indexed]
    public Guid DisciplineId { get; set; }

    // Navigation properties
    public virtual LicensureCompact LicensureCompact { get; set; }
    public virtual Discipline Discipline { get; set; }
}
