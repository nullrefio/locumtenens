namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Where an <see cref="Interview"/> has got to. Stored as its underlying <c>int</c>, so the
/// numeric values are contractual — append, never renumber.
/// </summary>
/// <remarks>
/// A declined or cancelled interview stays on the record rather than being deleted, so the
/// application timeline reads truthfully — the same reasoning that keeps
/// <c>JobApplication.IsWithdrawn</c> orthogonal to the stage an application reached. That is why
/// the terminal outcomes are states here rather than the absence of a row.
/// </remarks>
public enum InterviewStatusConstants
{
    /// <summary>Slots are out with the clinician and none has been picked.</summary>
    Proposed = 0,

    /// <summary>The clinician selected a slot, which stamped <see cref="Interview.ScheduledStart"/>.</summary>
    Confirmed = 1,

    /// <summary>The clinician turned the invitation down.</summary>
    Declined = 2,

    /// <summary>The facility proposed a fresh set of slots after a confirmed time fell through.</summary>
    Rescheduled = 3,

    /// <summary>It happened.</summary>
    Completed = 4,

    /// <summary>The facility called it off.</summary>
    Cancelled = 5,

    /// <summary>The clinician did not attend a confirmed interview.</summary>
    NoShow = 6,
}
