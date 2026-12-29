namespace Nullref.LocumTenens.DataStorage.Entity;

/// <summary>
/// One run of the "push everything to HireHub" sync, from the moment a site admin asked for it.
/// The API only records the request; a background worker claims <see cref="HirehubSyncStatusConstants.Queued"/>
/// rows, runs them and writes progress back so the Admin screen can poll it.
/// </summary>
/// <remarks>
/// A full catalog is thousands of requests against HireHub's 600-a-minute limit, so a sync can run
/// for many minutes — far longer than a web request may. The row is the hand-off between the
/// request and the worker, and survives a restart: a run still <c>Running</c> at startup is marked
/// <see cref="HirehubSyncStatusConstants.Failed"/> rather than left looking alive.
/// Foreign-key-free for the same reason as <see cref="HirehubConnection"/>.
/// </remarks>
public class HirehubSyncRun : AuditableEntityBase
{
    public readonly struct MaxLengthValues
    {
        public const int Stage = 30;
        public const int Message = 1000;
    }

    [PrimaryKeyExtended(clustered: false)]
    public Guid Id { get; internal set; } = Guid.NewGuid();

    [Required]
    [Indexed]
    [EnumConstraint(typeof(HirehubSyncStatusConstants))]
    public HirehubSyncStatusConstants Status { get; set; } = HirehubSyncStatusConstants.Queued;

    public Guid? RequestedByFacilityUserId { get; set; }

    /// <summary>
    /// Only records created or changed at or after this (UTC) were sent. Null is a full sync. An
    /// incremental run starts from the last <see cref="HirehubSyncStatusConstants.Completed"/> run,
    /// so a run that ended with errors is retried by the next one.
    /// </summary>
    public DateTime? Since { get; set; }

    public DateTime? StartedTimestamp { get; set; }

    public DateTime? FinishedTimestamp { get; set; }

    /// <summary>The stage the worker is on now: Users, Jobs, Candidates or Applications.</summary>
    [MaxLength(MaxLengthValues.Stage)]
    public string? Stage { get; set; }

    /// <summary>The per-stage tallies (<c>HirehubRunProgress</c>) as JSON, rewritten as the run progresses.</summary>
    [MaxLengthUnbounded]
    public string? ResultJson { get; set; }

    /// <summary>Why the run stopped or failed, in words a site admin can act on.</summary>
    [MaxLength(MaxLengthValues.Message)]
    public string? Message { get; set; }
}
