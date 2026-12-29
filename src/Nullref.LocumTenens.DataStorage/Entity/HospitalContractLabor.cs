namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One hospital's contract (agency) labor and salary lines from its latest CMS Hospital Provider Cost Report, with the
/// county it sits in. Public data from the build script's aggregate file, loaded by the seeder and never rebased.
/// </summary>
/// <remarks>
/// Hospitals are named here because the admin buyer-targets tab and the facility "your market" comparison need them; the
/// public market pages read only <c>HospitalContractLaborState</c> and band summaries of this table, and never print a
/// name. A blank <see cref="ContractLaborDirectCare"/> means the report claimed no contract labor: it is not a zero.
/// </remarks>
public class HospitalContractLabor : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Ccn = 6;
        public const int Name = 200;
        public const int City = 100;
        public const int CountyFips = 5;
        public const int RuralUrban = 10;
        public const int MedicareRuralClass = 10;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    /// <summary>The CMS certification number (provider number), six characters.</summary>
    [Required]
    [MaxLength(MaxLengthValues.Ccn)]
    public string Ccn { get; set; }

    [Required]
    [MaxLength(MaxLengthValues.Name)]
    public string Name { get; set; }

    [MaxLength(MaxLengthValues.City)]
    public string? City { get; set; }

    [Required]
    [Indexed(name: "HospitalContractLaborStateId", columnIndex: 0)]
    public Guid StateId { get; set; }

    /// <summary>The five-digit county code, from the ZIP table or, failing that, the county name; null when neither matched.</summary>
    [MaxLength(MaxLengthValues.CountyFips)]
    public string? CountyFips { get; set; }

    /// <summary>
    /// "Rural" or "Urban" by geography: the Medicare CBSA on the report (state rural codes are 99900 and above), else the
    /// county's own CBSA (none means outside every metro and micro area, so rural); null when neither is known.
    /// </summary>
    [MaxLength(MaxLengthValues.RuralUrban)]
    public string? RuralUrban { get; set; }

    /// <summary>
    /// "Rural" or "Urban" as the cost report's Medicare payment class has it; null when blank. Many metro hospitals
    /// reclassify as rural for payment (42 CFR 412.103), so this is not where the hospital is. Never used for the rural/urban split.
    /// </summary>
    [MaxLength(MaxLengthValues.MedicareRuralClass)]
    public string? MedicareRuralClass { get; set; }

    public int? Beds { get; set; }

    /// <summary>Full-time equivalent employees on payroll.</summary>
    public decimal? Ftes { get; set; }

    /// <summary>Contract labor, direct patient care, in dollars. Null when none was claimed.</summary>
    public decimal? ContractLaborDirectCare { get; set; }

    /// <summary>Total salaries (adjusted), in dollars. Null when the report gives none.</summary>
    public decimal? TotalSalaries { get; set; }

    public DateTime? FiscalYearBegin { get; set; }

    public DateTime? FiscalYearEnd { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
