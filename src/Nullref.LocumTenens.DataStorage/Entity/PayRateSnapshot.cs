namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One cell of the Rate Benchmarks aggregate for one day: the typical pay (25th percentile,
/// median, 75th percentile) of the open postings in a discipline × specialty × state × comp-unit
/// cell. A null <see cref="DisciplineId"/>, <see cref="SpecialtyId"/> or <see cref="StateId"/>
/// means that axis is rolled up (all disciplines, all specialties, the whole country).
/// </summary>
/// <remarks>
/// <para>
/// Derived data: the snapshot job rebuilds a day from the open postings and nothing else writes
/// here, so it is safe to delete. Pages read snapshots and never scan jobs, which keeps them fast
/// and gives the trend chart a history. A cell is always one <see cref="CompUnit"/> — pay is
/// never averaged across units.
/// </para>
/// <para>
/// Each posting contributes one value, the midpoint of its band (or its single figure). Min and
/// max are deliberately not stored, so one outlier cannot define a range, and a cell below the
/// minimum posting count is not written at all, which also stops one facility's rate being exposed
/// through the tool.
/// </para>
/// </remarks>
public class PayRateSnapshot : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The day the snapshot describes (UTC, no time part).</summary>
    [Required]
    [Indexed(name: "PayRateSnapshotSnapshotDate", columnIndex: 0)]
    public DateTime SnapshotDate { get; set; }

    [Indexed(name: "PayRateSnapshotSpecialtyIdStateIdCompUnitSnapshotDate", columnIndex: 0)]
    public Guid? SpecialtyId { get; set; }

    [Indexed(name: "PayRateSnapshotDisciplineIdStateIdCompUnitSnapshotDate", columnIndex: 0)]
    public Guid? DisciplineId { get; set; }

    [Indexed(name: "PayRateSnapshotSpecialtyIdStateIdCompUnitSnapshotDate", columnIndex: 1)]
    [Indexed(name: "PayRateSnapshotDisciplineIdStateIdCompUnitSnapshotDate", columnIndex: 1)]
    public Guid? StateId { get; set; }

    [Required]
    [Indexed(name: "PayRateSnapshotSpecialtyIdStateIdCompUnitSnapshotDate", columnIndex: 2)]
    [Indexed(name: "PayRateSnapshotDisciplineIdStateIdCompUnitSnapshotDate", columnIndex: 2)]
    [EnumConstraint(typeof(CompUnitConstants))]
    public CompUnitConstants CompUnit { get; set; }

    /// <summary>How many open postings the cell summarises. Never below the configured minimum.</summary>
    [Required]
    public int PostingCount { get; set; }

    [Required]
    public decimal P25 { get; set; }

    [Required]
    public decimal Median { get; set; }

    [Required]
    public decimal P75 { get; set; }

    // Navigation properties
    public virtual Specialty? Specialty { get; set; }
    public virtual Discipline? Discipline { get; set; }
    public virtual State? State { get; set; }
}
