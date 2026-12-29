namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The state-level measures the market data layer can map, one value per state. Crosses the API by
/// name; the numeric values are contractual (append, never renumber).
/// </summary>
public enum MarketMetricConstants
{
    /// <summary>
    /// HRSA's projected supply as a share of projected demand for one profession in one year
    /// (1.00 is balanced, 0.50 is half the workforce the model says is needed). Public data.
    /// </summary>
    ProjectedAdequacy = 0,

    /// <summary>
    /// The share of nursing-home RN, LPN and CNA hours that were bought from staffing agencies
    /// (CMS Payroll-Based Journal), latest quarter. Public data.
    /// </summary>
    NursingHomeAgencyShare = 1,

    /// <summary>
    /// Hospitals' contract labor for direct patient care as a share of their total salaries
    /// (CMS hospital cost reports). Public data.
    /// </summary>
    HospitalContractLaborShare = 2,

    /// <summary>
    /// BEA regional price parity, all items, the national average being 100. What a dollar buys
    /// in the state relative to the country. Public data.
    /// </summary>
    PriceParity = 3,
}
