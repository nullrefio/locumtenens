namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// What the NPI registry said the last time a clinician's NPI number and last name were checked.
/// Stored as its underlying <c>int</c>, so the numeric values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// A registry outage is never recorded here: an unreachable registry leaves the status as it was,
/// because "we could not ask" must not look like "the registry said no".
/// </remarks>
public enum NpiCheckStatusConstants
{
    /// <summary>No NPI on file, or it has not been checked since it (or the last name) last changed.</summary>
    [Display(Name = "Not checked")]
    [Description("No NPI on file, or it has not been checked since it or the last name last changed.")]
    NotChecked = 0,

    /// <summary>An active provider with this NPI and last name exists in the registry.</summary>
    [Display(Name = "Matched")]
    [Description("An active provider with this NPI and last name exists in the registry.")]
    Matched = 1,

    /// <summary>The registry answered and found no active provider with this NPI and last name.</summary>
    [Display(Name = "Not matched")]
    [Description("The registry answered and found no active provider with this NPI and last name.")]
    NotMatched = 2,
}
