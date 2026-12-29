namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// What a notification is about. A client uses this to decide where a tap or a click lands, so the
/// names are contractual in the same way the wire names of <c>JobApplicationStatus</c> are —
/// enums go over the wire as names, and renaming a member here breaks whatever routed on it.
/// </summary>
/// <remarks>
/// There is deliberately no "interview reminder" member. Nothing in this solution runs on a
/// schedule — no worker host, no timer — so a category nothing can ever raise would exist only to
/// be enumerated. Add it with the thing that sends it.
/// </remarks>
public enum NotificationCategoryConstants
{
    /// <summary>A clinician applied to one of the facility's postings.</summary>
    ApplicationReceived,

    /// <summary>An application moved to a new pipeline stage.</summary>
    ApplicationStatus,

    /// <summary>A new message arrived on a conversation the recipient is part of.</summary>
    Message,

    /// <summary>A saved search has matches the clinician has not seen.</summary>
    JobAlert,

    /// <summary>A facility proposed interview times, or re-proposed them after a reschedule.</summary>
    InterviewInvite,

    /// <summary>An offer left <c>Draft</c> and is now with the clinician, or was withdrawn again.</summary>
    OfferExtended,

    /// <summary>The clinician accepted or declined an offer.</summary>
    OfferResponse,

    /// <summary>A state license is within the expiry window, or has already lapsed.</summary>
    LicenseExpiring,

    /// <summary>
    /// An <c>Admin</c> invited somebody to a seat at their facility. The link that sets the password
    /// travels by <c>IPasswordResetDelivery</c> — an invited seat cannot sign in yet, so this is the
    /// courtesy copy for a person who already has a session somewhere, not the invitation itself.
    /// </summary>
    FacilitySeatInvite,
}
