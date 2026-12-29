namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// How much of a county a geographic HRSA shortage-area designation covers. Crosses the API by name; the numeric values
/// are contractual (append, never renumber).
/// </summary>
public enum ShortageCoverageConstants
{
    /// <summary>The designation is the whole county (HRSA component type "Single County").</summary>
    Whole = 0,

    /// <summary>Only parts of the county: census tracts or county subdivisions.</summary>
    Partial = 1,
}
