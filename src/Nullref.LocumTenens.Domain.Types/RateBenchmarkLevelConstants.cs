namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Which snapshot cell a rate benchmark was actually read from. A cell with too few postings is
/// not written, so the read falls back to the next wider cell, in this order. Not stored: it is
/// part of the answer so the page can say which fallback it used. The numeric values cross the
/// API and are contractual — append, never renumber.
/// </summary>
public enum RateBenchmarkLevelConstants
{
    /// <summary>The cell that was asked for (for example the specialty in the state).</summary>
    Requested = 0,

    /// <summary>The credential across the state asked for, because the specialty in that state was too thin.</summary>
    DisciplineInState = 1,

    /// <summary>The specialty across the country, because the state was too thin.</summary>
    SpecialtyNationally = 2,
}
