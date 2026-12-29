namespace Nullref.LocumTenens.Integrations.Hirehub.Models;

/// <summary>The tally of one sync of one kind of record.</summary>
public sealed class HirehubSyncResult
{
    /// <summary>Failures kept in <see cref="Failures"/>; the count in <see cref="Failed"/> is always exact.</summary>
    public const int MaxRecordedFailures = 100;

    private readonly List<HirehubPushResult> _failures = [];

    public int Created { get; private set; }
    public int Updated { get; private set; }
    public int Unchanged { get; private set; }
    public int Skipped { get; private set; }
    public int Failed { get; private set; }

    /// <summary>Candidates only: resumes uploaded because HireHub did not hold one yet.</summary>
    public int ResumesUploaded { get; internal set; }

    /// <summary>Users only: how many people HireHub emailed a set-password link to.</summary>
    public int InvitesSent { get; private set; }

    /// <summary>How many records this stage meant to send when it started (known before the first push).</summary>
    public int Planned { get; internal set; }

    public int Total => Created + Updated + Unchanged + Skipped + Failed;

    /// <summary>True when the sync stopped early on a problem that would hit every record (see <see cref="HirehubPushResult.IsFatal"/>).</summary>
    public bool Aborted { get; private set; }

    public string? AbortReason { get; private set; }

    public IReadOnlyList<HirehubPushResult> Failures => _failures;

    internal void Add(HirehubPushResult result)
    {
        if (result.InviteSent) InvitesSent++;
        switch (result.Outcome)
        {
            case HirehubPushOutcome.Created: Created++; break;
            case HirehubPushOutcome.Updated: Updated++; break;
            case HirehubPushOutcome.Unchanged: Unchanged++; break;
            case HirehubPushOutcome.Skipped: Skipped++; break;
            default:
                Failed++;
                if (_failures.Count < MaxRecordedFailures) _failures.Add(result);
                break;
        }
    }

    internal void Abort(string? reason)
    {
        Aborted = true;
        AbortReason = reason;
    }
}

/// <summary>
/// The result of <c>IHirehubSyncService.Sync</c>: users first (jobs may name one as their recruiter),
/// then candidates and jobs, then the applications that join them.
/// </summary>
public sealed class HirehubFullSyncResult
{
    public HirehubSyncResult Users { get; init; } = new();
    public HirehubSyncResult Candidates { get; init; } = new();
    public HirehubSyncResult Jobs { get; init; } = new();
    public HirehubSyncResult JobApplications { get; init; } = new();

    public bool Aborted => Users.Aborted || Candidates.Aborted || Jobs.Aborted || JobApplications.Aborted;
    public int Failed => Users.Failed + Candidates.Failed + Jobs.Failed + JobApplications.Failed;
}

/// <summary>The kinds of record a sync sends, in the order it sends them.</summary>
public enum HirehubSyncStage
{
    Users = 0,
    Candidates = 1,
    Jobs = 2,
    Applications = 3,
}

/// <summary>
/// Told how far a sync has got: once when a stage starts (with <see cref="HirehubSyncResult.Planned"/>
/// set) and again after every batch. A sync can run for many minutes, so whoever started it reads
/// this to show progress; implementations should be cheap or throttle themselves.
/// </summary>
public interface IHirehubSyncProgress
{
    Task Report(HirehubSyncStage stage, HirehubSyncResult result);
}
