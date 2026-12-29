namespace Nullref.LocumTenens.Domain.Types;

/// <summary>
/// Where one run of the HireHub sync has got to. Stored as its underlying <c>int</c>, so the
/// numeric values are contractual — append, never renumber.
/// </summary>
public enum HirehubSyncStatusConstants
{
    /// <summary>Requested from the Admin screen; the background worker has not picked it up yet.</summary>
    [Display(Name = "Queued")]
    [Description("Requested from the Admin screen; the background worker has not picked it up yet.")]
    Queued = 0,

    /// <summary>The worker is pushing records to HireHub now.</summary>
    [Display(Name = "Running")]
    [Description("The worker is pushing records to HireHub now.")]
    Running = 1,

    /// <summary>Every record was sent (or deliberately skipped) without a failure.</summary>
    [Display(Name = "Completed")]
    [Description("Every record was sent (or deliberately skipped) without a failure.")]
    Completed = 2,

    /// <summary>The run reached the end, but HireHub refused some individual records.</summary>
    [Display(Name = "Completed with errors")]
    [Description("The run reached the end, but HireHub refused some individual records.")]
    CompletedWithErrors = 3,

    /// <summary>Stopped early on a problem that would fail every record: a bad token, an inactive client, the rate limit.</summary>
    [Display(Name = "Stopped")]
    [Description("Stopped early on a problem that would fail every record: a bad token, an inactive client, the rate limit.")]
    Aborted = 4,

    /// <summary>The run itself broke, or the API restarted while it was running.</summary>
    [Display(Name = "Failed")]
    [Description("The run itself broke, or the API restarted while it was running.")]
    Failed = 5,
}
