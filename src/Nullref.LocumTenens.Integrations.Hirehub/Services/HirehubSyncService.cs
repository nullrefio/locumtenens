namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

public interface IHirehubSyncService
{
    /// <summary>
    /// Brings HireHub up to date in dependency order: users first (a job may name one as its
    /// recruiter), then clinicians (HireHub calls them candidates), then jobs, then the applications that join a clinician to a
    /// job. Pass <paramref name="since"/> (UTC) to send only what was created or changed at or
    /// after it; leave it out for a full push. A stage that hits a problem which would fail every
    /// record (a bad token, an inactive client) stops the whole run. <paramref name="progress"/>
    /// hears about every stage as it goes.
    /// </summary>
    Task<HirehubFullSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null);
}

[ScopedLifetime]
public sealed class HirehubSyncService : LoggerContainer, IHirehubSyncService
{
    private readonly IHirehubUserService _users;
    private readonly IHirehubJobService _jobs;
    private readonly IHirehubClinicianService _clinicians;
    private readonly IHirehubApplicationService _applications;

    public HirehubSyncService(
        ILoggerFactory loggerFactory,
        IHirehubUserService users,
        IHirehubJobService jobs,
        IHirehubClinicianService clinicians,
        IHirehubApplicationService applications)
        : base(loggerFactory)
    {
        _users = users.ThrowIfArgumentNull();
        _jobs = jobs.ThrowIfArgumentNull();
        _clinicians = clinicians.ThrowIfArgumentNull();
        _applications = applications.ThrowIfArgumentNull();
    }

    public async Task<HirehubFullSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null)
    {
        var users = await _users.Sync(since, progress);
        if (users.Aborted) return Finish(new HirehubFullSyncResult { Users = users });

        var candidates = await _clinicians.Sync(since, progress);
        if (candidates.Aborted) return Finish(new HirehubFullSyncResult { Users = users, Candidates = candidates });

        var jobs = await _jobs.Sync(since, progress);
        if (jobs.Aborted) return Finish(new HirehubFullSyncResult { Users = users, Candidates = candidates, Jobs = jobs });

        var applications = await _applications.Sync(since, progress);
        return Finish(new HirehubFullSyncResult { Users = users, Candidates = candidates, Jobs = jobs, JobApplications = applications });
    }

    private HirehubFullSyncResult Finish(HirehubFullSyncResult result)
    {
        _logger.LogInformation(
            "HireHub sync finished: users {UsersTotal} ({UsersFailed} failed), candidates {CandidatesTotal} ({CandidatesFailed} failed), jobs {JobsTotal} ({JobsFailed} failed), applications {ApplicationsTotal} ({ApplicationsFailed} failed), aborted {Aborted}.",
            result.Users.Total, result.Users.Failed,
            result.Candidates.Total, result.Candidates.Failed,
            result.Jobs.Total, result.Jobs.Failed,
            result.JobApplications.Total, result.JobApplications.Failed,
            result.Aborted);
        return result;
    }
}
