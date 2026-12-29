namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The three kinds of HRSA health professional shortage area (HPSA). A county can be designated for one, two or
/// all three, and each has its own score. Crosses the API by name; the numeric values are contractual (append,
/// never renumber).
/// </summary>
public enum ShortageDisciplineConstants
{
    /// <summary>Primary care HPSA. The one the job badge and the search filter use.</summary>
    Primary = 0,

    /// <summary>Dental health HPSA.</summary>
    Dental = 1,

    /// <summary>Mental health HPSA.</summary>
    Mental = 2,
}
