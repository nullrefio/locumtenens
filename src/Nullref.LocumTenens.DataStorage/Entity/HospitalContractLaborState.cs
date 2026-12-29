namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// What a state's hospitals reported for contract labor in direct patient care in the CMS hospital
/// cost-report file, next to their total salaries. State totals only: no hospital is named.
/// </summary>
/// <remarks>
/// <para>
/// A cost report is self-reported, lags by a year or more, and the contract-labor line is not split
/// by profession. <see cref="ContractLaborOnSalariedReports"/> is the numerator that pairs with
/// <see cref="TotalSalaries"/>: contract labor on the reports that also state salaries, where a blank
/// contract-labor line counts as none claimed. <see cref="ContractLaborDirectCare"/> is the state's
/// full total.
/// </para>
/// </remarks>
public class HospitalContractLaborState : AuditableEntityBase
{
    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    public Guid StateId { get; set; }

    /// <summary>Cost reports in the file for the state.</summary>
    [Required]
    public int ReportCount { get; set; }

    [Required]
    public int ReportsWithSalaries { get; set; }

    /// <summary>Reports that claimed any contract labor for direct patient care.</summary>
    [Required]
    public int ReportsWithContractLabor { get; set; }

    /// <summary>Dollars.</summary>
    [Required]
    public decimal ContractLaborDirectCare { get; set; }

    /// <summary>Total salaries (adjusted), in dollars, over the reports that state them.</summary>
    [Required]
    public decimal TotalSalaries { get; set; }

    /// <summary>Contract labor in dollars on the reports counted in <see cref="TotalSalaries"/>.</summary>
    [Required]
    public decimal ContractLaborOnSalariedReports { get; set; }

    // Navigation properties
    public virtual State? State { get; set; }
}
