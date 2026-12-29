namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Where a <see cref="JobApplication"/> came from, so hiring analytics can attribute a placement
/// to a channel. Stored as its underlying <c>int</c>, so the numeric values are contractual —
/// append, never renumber.
/// </summary>
/// <remarks>
/// <see cref="Website"/> is 0 and the default because an unset column has to mean something, and
/// "it came through the site" is the only assumption that is safe to make about a row nobody
/// stamped. An application attributed to the wrong channel is worse than one attributed to the
/// obvious one.
/// </remarks>
public enum ApplicationSourceConstants
{
    /// <summary>The public website. The default when nothing says otherwise.</summary>
    Website = 0,

    /// <summary>A mobile client. Nothing sets this today — this repo has no mobile app.</summary>
    Mobile = 1,

    /// <summary>Came in through a referral.</summary>
    Referral = 2,

    /// <summary>Entered on the clinician's behalf by a recruiter.</summary>
    Recruiter = 3,

    /// <summary>Followed a saved-search alert.</summary>
    JobAlert = 4,
}
