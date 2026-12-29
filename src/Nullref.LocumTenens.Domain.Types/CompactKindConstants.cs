namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// The three genuinely different things an interstate licensure compact can do. Stored as its
/// underlying <c>int</c>, so the numeric values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// Kept separate because the page wording and the planner rules differ for each: an expedited
/// route (IMLC) is never described as "already licensed", and a privilege is never described as a
/// full license.
/// </remarks>
public enum CompactKindConstants
{
    /// <summary>A license from the home state is valid in every member state (the Nurse Licensure Compact).</summary>
    MultistateLicense = 0,

    /// <summary>A faster route to a full license in each member state — still one license per state (IMLC).</summary>
    ExpeditedLicense = 1,

    /// <summary>Practice under the home license, often limited to telehealth or a number of days (PSYPACT, PT, ASLP, Counseling and others).</summary>
    PracticePrivilege = 2
}
