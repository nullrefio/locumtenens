namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Where a proposed rate falls against comparable open postings. <see cref="Low"/> is strictly
/// below the 25th percentile, <see cref="High"/> strictly above the 75th, and everything in
/// between (the boundaries included) is <see cref="Typical"/>. The numeric values cross the API:
/// append, never renumber.
/// </summary>
public enum RateBandConstants
{
    Low = 0,
    Typical = 1,
    High = 2,
}
