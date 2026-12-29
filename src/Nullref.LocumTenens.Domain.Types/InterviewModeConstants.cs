namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// How an <see cref="Interview"/> is held. Stored as its underlying <c>int</c>, so the numeric
/// values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// The mode decides which of <see cref="Interview.MeetingUrl"/> and <see cref="Interview.Location"/>
/// the clients render, which is why it is a closed set in code rather than a lookup table.
/// </remarks>
public enum InterviewModeConstants
{
    /// <summary>A phone screen.</summary>
    Phone = 0,

    /// <summary>A video call — <see cref="Interview.MeetingUrl"/> carries the link.</summary>
    Video = 1,

    /// <summary>In person — <see cref="Interview.Location"/> carries the address.</summary>
    OnSite = 2,
}
