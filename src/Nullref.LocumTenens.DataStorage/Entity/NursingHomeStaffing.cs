namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One nursing home's CMS Payroll-Based Journal staffing for one calendar quarter: direct-care hours (RN, LPN, nursing
/// assistant) with the contract (agency) part, and resident-days. Public data from the build script's aggregate file,
/// loaded by the seeder and never rebased. Named homes are for the admin buyer-targets tab and band summaries only.
/// </summary>
public class NursingHomeStaffing : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int ProviderNumber = 6;
        public const int Name = 200;
        public const int City = 100;
        public const int CountyFips = 5;
        public const int Quarter = 6;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [MaxLength(MaxLengthValues.ProviderNumber)]
    public string ProviderNumber { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [Required]
    [Indexed(name: "NursingHomeStaffingStateIdQuarter", columnIndex: 0)]
    public Guid StateId { get; set; }

    /// <summary>The five-digit county code (the state's FIPS plus the file's county code); null when the file has none.</summary>
    [MaxLength(MaxLengthValues.CountyFips)]
    public string? CountyFips { get; set; }

    /// <summary>Calendar quarter in CMS's form, for example <c>2026Q2</c>.</summary>
    [Required]
    [Indexed(name: "NursingHomeStaffingStateIdQuarter", columnIndex: 1)]
    [MaxLength(MaxLengthValues.Quarter)]
    public string Quarter { get; set; }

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
