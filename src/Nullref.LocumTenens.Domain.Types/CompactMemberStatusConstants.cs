namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// How far a state's membership of a <c>LicensureCompact</c> has got. Stored as its underlying
/// <c>int</c>, so the numeric values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// Only <see cref="Issuing"/> ever produces a route in the planner. A compact being enacted in a
/// state's law is not the same as that state issuing licenses or privileges under it.
/// </remarks>
public enum CompactMemberStatusConstants
{
    /// <summary>Passed into the state's law; nothing is being issued yet.</summary>
    Enacted = 0,

    /// <summary>Being put into operation; nothing is being issued yet.</summary>
    Implementing = 1,

    /// <summary>Actually issuing licenses or privileges. The only status that counts as a route.</summary>
    Issuing = 2,

    /// <summary>The state has left the compact.</summary>
    Withdrawn = 3
}
