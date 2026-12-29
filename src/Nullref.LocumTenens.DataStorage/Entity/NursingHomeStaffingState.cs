namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One quarter of CMS Payroll-Based Journal nursing-home staffing hours for a state: hours worked
/// by RNs, LPNs and nursing assistants, and how many of them were contract (agency) hours. State
/// totals only: no nursing home is named. Direct-care hours only; directors of nursing and
/// administrative RN hours are not counted.
/// </summary>
public class NursingHomeStaffingState : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Quarter = 6;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    public Guid StateId { get; set; }

    /// <summary>Calendar quarter in CMS's form, for example <c>2026Q2</c>.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Quarter)]
    public string Quarter { get; set; }

    /// <summary>Distinct nursing homes that reported in the quarter.</summary>
    [Required]
    public int HomeCount { get; set; }

    [Required]
    public decimal RnHours { get; set; }

    [Required]
    public decimal RnContractHours { get; set; }

    [Required]
    public decimal LpnHours { get; set; }

    [Required]
    public decimal LpnContractHours { get; set; }

    [Required]
    public decimal CnaHours { get; set; }

    [Required]
    public decimal CnaContractHours { get; set; }

    /// <summary>Resident-days (the sum of the daily census).</summary>
    [Required]
    public decimal ResidentDays { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
