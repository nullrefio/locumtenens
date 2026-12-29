namespace Nullref.LocumTenens.Integrations.Hirehub.Models;

public enum HirehubPushOutcome
{
    /// <summary>HireHub had never seen this record and now holds it.</summary>
    Created = 0,

    /// <summary>HireHub already held the record and took the new values.</summary>
    Updated = 1,

    /// <summary>
    /// HireHub answered but changed nothing: the payload was older than what it stores, or it was a
    /// create-once record (an application) it already had.
    /// </summary>
    Unchanged = 2,

    /// <summary>Nothing was sent, on purpose: the integration is off, or the record is not one HireHub should hold.</summary>
    Skipped = 3,

    /// <summary>The push did not go through. The reason is in <see cref="HirehubPushResult.Message"/>.</summary>
    Failed = 4,
}

/// <summary>
/// What happened to one record pushed to HireHub. The integration services never throw at their
/// caller - a job save must not fail because an outside system is down - so every outcome,
/// including a failure, comes back as one of these.
/// </summary>
public sealed class HirehubPushResult
{
    public HirehubPushOutcome Outcome { get; init; }

    /// <summary>The Locum Tenens row this was about.</summary>
    public Guid EntityId { get; init; }

    /// <summary>The id HireHub knows the record by - ours, see <see cref="HirehubExternalId"/>.</summary>
    public string ExternalId { get; init; } = string.Empty;

    /// <summary>HireHub's own id for the record, when it answered with one.</summary>
    public Guid? HirehubId { get; init; }

    /// <summary>HireHub's stable machine-readable error code (<c>validation_failed</c>, ...), when it sent one.</summary>
    public string? Code { get; init; }

    public string? Message { get; init; }

    /// <summary>
    /// A problem that will hit every record the same way - a bad or revoked token, an inactive
    /// integration client, the rate limit - so a batch should stop rather than keep trying.
    /// </summary>
    public bool IsFatal { get; init; }

    /// <summary>
    /// Candidates only: whether HireHub already holds a resume this integration uploaded.
    /// </summary>
    public bool? HasResume { get; init; }

    /// <summary>
    /// Users only: HireHub emailed this person a link to set a password because the push created
    /// their account (or they had not chosen a password yet).
    /// </summary>
    public bool InviteSent { get; init; }

    public bool Succeeded => Outcome != HirehubPushOutcome.Failed;

    public static HirehubPushResult Skipped(Guid entityId, string externalId, string message) => new()
    {
        Outcome = HirehubPushOutcome.Skipped,
        EntityId = entityId,
        ExternalId = externalId,
        Message = message,
    };

    public static HirehubPushResult Failed(Guid entityId, string externalId, string message, string? code = null, bool isFatal = false) => new()
    {
        Outcome = HirehubPushOutcome.Failed,
        EntityId = entityId,
        ExternalId = externalId,
        Message = message,
        Code = code,
        IsFatal = isFatal,
    };

    public static HirehubPushResult Sent(Guid entityId, string externalId, Guid? hirehubId, bool created, bool applied, bool? hasResume = null, bool inviteSent = false) => new()
    {
        Outcome = created ? HirehubPushOutcome.Created : applied ? HirehubPushOutcome.Updated : HirehubPushOutcome.Unchanged,
        EntityId = entityId,
        ExternalId = externalId,
        HirehubId = hirehubId,
        HasResume = hasResume,
        InviteSent = inviteSent,
    };
}
