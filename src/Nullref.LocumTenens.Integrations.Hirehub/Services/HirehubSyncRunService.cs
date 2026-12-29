using System.Text.Json;
using Nullref.Common.ModelBases.Exceptions;

namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

/// <summary>
/// The hand-off between a site admin pressing Sync and the background worker that does the work.
/// A full catalog is thousands of requests against HireHub's rate limit, so it cannot happen inside
/// a web request: <see cref="Queue"/> records the request, the worker <see cref="ClaimNext"/>s and
/// <see cref="Run"/>s it, and the Admin screen reads progress from the same row.
/// </summary>
public interface IHirehubSyncRunService
{
    /// <summary>
    /// Records a request to sync. <paramref name="fullSync"/> sends everything; otherwise only what
    /// changed since the last run that finished cleanly (everything, when there has been none).
    /// 422 when the integration is not configured, 409 when a sync is already queued or running.
    /// </summary>
    Task<DbEntity.HirehubSyncRun> Queue(Guid? requestedByFacilityUserId, bool fullSync);

    /// <summary>
    /// Queues an incremental sync on the schedule <c>Hirehub:AutoSyncIntervalMinutes</c> sets, or
    /// does nothing and returns null. It queues only when all of these hold: automatic syncing is
    /// on; the integration is configured; nothing is queued or running; a person has already run a
    /// sync that finished cleanly (the first sync sends everything, so it is never automatic); the
    /// last run ended at least one interval ago (thirty minutes after one that failed or stopped,
    /// so a bad token is not retried every interval); and a user, clinician, job or application
    /// has been created or changed since that clean run started. The run it queues has no
    /// requesting seat.
    /// </summary>
    Task<DbEntity.HirehubSyncRun?> QueueScheduled();

    Task<DbEntity.HirehubSyncRun?> GetLatest();

    Task<List<DbEntity.HirehubSyncRun>> GetRecent(int count);

    /// <summary>The oldest queued run, now marked running; null when there is nothing to do.</summary>
    Task<Guid?> ClaimNext();

    /// <summary>Runs a claimed sync to the end and records how it went. Never throws.</summary>
    Task Run(Guid runId);

    /// <summary>
    /// Marks every run still <c>Running</c> as failed. Called once at startup: nothing is running
    /// then, so a row that says otherwise belongs to a process that died mid-sync.
    /// </summary>
    Task RecoverInterrupted();
}

[ScopedLifetime]
public sealed class HirehubSyncRunService : LoggerContainer, IHirehubSyncRunService
{
    private static readonly JsonSerializerOptions s_json = new(JsonSerializerDefaults.Web);
    private static readonly TimeSpan s_progressInterval = TimeSpan.FromSeconds(2);

    /// <summary>How long automatic syncing waits after a run that failed or stopped, when that is longer than the interval.</summary>
    private static readonly TimeSpan s_failureWait = TimeSpan.FromMinutes(30);

    private readonly DataContext _context;
    private readonly HirehubSettings _settings;
    private readonly IHirehubSyncService _sync;
    private readonly IHirehubConnectionService _connection;

    public HirehubSyncRunService(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        IHirehubSyncService sync,
        IHirehubConnectionService connection)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
        _sync = sync.ThrowIfArgumentNull();
        _connection = connection.ThrowIfArgumentNull();
    }

    public async Task<DbEntity.HirehubSyncRun> Queue(Guid? requestedByFacilityUserId, bool fullSync)
    {
        await _connection.Load();
        if (!_settings.IsConfigured)
        {
            throw new RequestValidationException("Sync", "Save a HireHub API token (and leave the integration switched on) before syncing.");
        }

        var busy = await _context.HirehubSyncRun.AsNoTracking()
            .AnyAsync(x => x.Status == HirehubSyncStatusConstants.Queued || x.Status == HirehubSyncStatusConstants.Running);
        if (busy)
        {
            throw new EntityExistsException("A HireHub sync is already in progress. Wait for it to finish.");
        }

        DateTime? since = null;
        if (!fullSync)
        {
            since = await _context.HirehubSyncRun.AsNoTracking()
                .Where(x => x.Status == HirehubSyncStatusConstants.Completed && x.StartedTimestamp != null)
                .OrderByDescending(x => x.StartedTimestamp)
                .Select(x => x.StartedTimestamp)
                .FirstOrDefaultAsync();
        }

        var run = new DbEntity.HirehubSyncRun
        {
            Status = HirehubSyncStatusConstants.Queued,
            RequestedByFacilityUserId = requestedByFacilityUserId,
            Since = since,
        };
        _context.HirehubSyncRun.Add(run);
        await _context.SaveChangesAsync();
        _logger.LogInformation("HireHub sync {RunId} queued ({Kind}).", run.Id, since is null ? "full" : $"changes since {since:O}");

        return await Read(run.Id);
    }

    public async Task<DbEntity.HirehubSyncRun?> QueueScheduled()
    {
        if (_settings.AutoSyncIntervalMinutes <= 0) return null;

        await _connection.Load();
        if (!_settings.IsConfigured) return null;

        var runs = _context.HirehubSyncRun.AsNoTracking();
        if (await runs.AnyAsync(x => x.Status == HirehubSyncStatusConstants.Queued || x.Status == HirehubSyncStatusConstants.Running))
        {
            return null;
        }

        // The same cursor Queue uses for an incremental run. No clean run yet means a person has not
        // started the first sync, and that one is never automatic.
        var cursor = await runs
            .Where(x => x.Status == HirehubSyncStatusConstants.Completed && x.StartedTimestamp != null)
            .OrderByDescending(x => x.StartedTimestamp)
            .Select(x => x.StartedTimestamp)
            .FirstOrDefaultAsync();
        if (cursor is not { } since) return null;

        var last = await runs
            .OrderByDescending(x => x.CreatedTimestamp)
            .Select(x => new { x.Status, x.CreatedTimestamp, x.FinishedTimestamp })
            .FirstAsync();
        var wait = TimeSpan.FromMinutes(_settings.AutoSyncIntervalMinutes);
        if (last.Status is HirehubSyncStatusConstants.Failed or HirehubSyncStatusConstants.Aborted && wait < s_failureWait)
        {
            wait = s_failureWait;
        }

        if (DateTime.UtcNow - (last.FinishedTimestamp ?? last.CreatedTimestamp) < wait) return null;

        // Cheap enough to ask every time, and it keeps an idle board from filling the history with
        // empty runs. Deliberately looser than each stage's own filter: a spare run is harmless.
        var changed = await _context.Job.AsNoTracking().AnyAsync(x => x.ModifiedTimestamp >= since || x.CreatedTimestamp >= since)
            || await _context.Clinician.AsNoTracking().AnyAsync(x => x.ModifiedTimestamp >= since || x.CreatedTimestamp >= since)
            || await _context.FacilityUser.AsNoTracking().AnyAsync(x => x.ModifiedTimestamp >= since || x.CreatedTimestamp >= since)
            || await _context.JobApplication.AsNoTracking().AnyAsync(x => x.ModifiedTimestamp >= since || x.CreatedTimestamp >= since);
        if (!changed) return null;

        var run = new DbEntity.HirehubSyncRun
        {
            Status = HirehubSyncStatusConstants.Queued,
            RequestedByFacilityUserId = null,
            Since = since,
        };
        _context.HirehubSyncRun.Add(run);
        await _context.SaveChangesAsync();
        _logger.LogInformation("HireHub sync {RunId} queued automatically (changes since {Since:O}).", run.Id, since);

        return await Read(run.Id);
    }

    public async Task<DbEntity.HirehubSyncRun?> GetLatest()
        => await _context.HirehubSyncRun.AsNoTracking().OrderByDescending(x => x.CreatedTimestamp).FirstOrDefaultAsync();

    public async Task<List<DbEntity.HirehubSyncRun>> GetRecent(int count)
        => await _context.HirehubSyncRun.AsNoTracking().OrderByDescending(x => x.CreatedTimestamp).Take(Math.Clamp(count, 1, 50)).ToListAsync();

    public async Task<Guid?> ClaimNext()
    {
        var run = await _context.HirehubSyncRun
            .Where(x => x.Status == HirehubSyncStatusConstants.Queued)
            .OrderBy(x => x.CreatedTimestamp)
            .FirstOrDefaultAsync();
        if (run is null) return null;

        run.Status = HirehubSyncStatusConstants.Running;
        run.StartedTimestamp = DateTime.UtcNow;
        await _context.SaveChangesAsync();
        _context.ChangeTracker.Clear();
        return run.Id;
    }

    public async Task Run(Guid runId)
    {
        var tracker = new RunTracker();
        try
        {
            var run = await _context.HirehubSyncRun.FirstAsync(x => x.Id == runId);
            await _connection.Load();

            var progress = new RunProgressWriter(_context, run, tracker);
            var result = await _sync.Sync(run.Since, progress);

            tracker.Fill(result);
            run.Status = result.Aborted
                ? HirehubSyncStatusConstants.Aborted
                : result.Failed > 0 ? HirehubSyncStatusConstants.CompletedWithErrors : HirehubSyncStatusConstants.Completed;
            run.Message = Clip(result.Users.AbortReason ?? result.Candidates.AbortReason ?? result.Jobs.AbortReason ?? result.JobApplications.AbortReason, DbEntity.HirehubSyncRun.MaxLengthValues.Message);
            run.Stage = null;
            run.FinishedTimestamp = DateTime.UtcNow;
            run.ResultJson = JsonSerializer.Serialize(tracker.Progress, s_json);
            await _context.SaveChangesAsync();
            _logger.LogInformation("HireHub sync {RunId} finished: {Status}.", runId, run.Status);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "HireHub sync {RunId} failed.", runId);
            await Fail(runId, tracker, exception.Message);
        }
    }

    public async Task RecoverInterrupted()
    {
        var running = await _context.HirehubSyncRun.Where(x => x.Status == HirehubSyncStatusConstants.Running).ToListAsync();
        foreach (var run in running)
        {
            run.Status = HirehubSyncStatusConstants.Failed;
            run.Message = "The API restarted while this sync was running. Start it again; records already sent are not sent twice.";
            run.Stage = null;
            run.FinishedTimestamp = DateTime.UtcNow;
        }

        if (running.Count > 0)
        {
            await _context.SaveChangesAsync();
            _logger.LogWarning("Marked {Count} interrupted HireHub sync run(s) as failed.", running.Count);
        }
    }

    private async Task<DbEntity.HirehubSyncRun> Read(Guid runId)
        => await _context.HirehubSyncRun.AsNoTracking().FirstAsync(x => x.Id == runId);

    private async Task Fail(Guid runId, RunTracker tracker, string message)
    {
        try
        {
            _context.ChangeTracker.Clear();
            var run = await _context.HirehubSyncRun.FirstAsync(x => x.Id == runId);
            run.Status = HirehubSyncStatusConstants.Failed;
            run.Message = Clip($"The sync stopped unexpectedly: {message}", DbEntity.HirehubSyncRun.MaxLengthValues.Message);
            run.Stage = null;
            run.FinishedTimestamp = DateTime.UtcNow;
            run.ResultJson = JsonSerializer.Serialize(tracker.Progress, s_json);
            await _context.SaveChangesAsync();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogError(exception, "Could not record the failure of HireHub sync {RunId}.", runId);
        }
    }

    private static string? Clip(string? text, int max)
        => string.IsNullOrEmpty(text) ? null : text.Length <= max ? text : text[..(max - 1)] + "…";

    /// <summary>The per-stage tallies of one run, shared by the progress writer and the final write.</summary>
    private sealed class RunTracker
    {
        public HirehubRunProgress Progress { get; } = new();

        public void Update(HirehubSyncStage stage, HirehubSyncResult result, bool finished)
        {
            var target = For(stage);

            if (!finished)
            {
                // Called from Report, i.e. while the stage is genuinely running. Stages run one after
                // another, so the moment this one is first reported is also when every earlier one ended.
                var now = DateTime.UtcNow;
                target.StartedTimestamp ??= now;
                for (var earlier = 0; earlier < (int)stage; earlier++)
                {
                    var previous = For((HirehubSyncStage)earlier);
                    if (previous.StartedTimestamp is not null) previous.FinishedTimestamp ??= now;
                }
            }

            target.Started = true;
            target.Finished = finished;
            target.Planned = result.Planned;
            target.Created = result.Created;
            target.Updated = result.Updated;
            target.Unchanged = result.Unchanged;
            target.Skipped = result.Skipped;
            target.Failed = result.Failed;
            target.InvitesSent = result.InvitesSent;
            target.ResumesUploaded = result.ResumesUploaded;

            Progress.Failures.RemoveAll(x => x.Stage == stage.ToString());
            Progress.Failures.AddRange(result.Failures.Take(HirehubRunProgress.MaxRecordedFailures).Select(x => new HirehubRunFailure
            {
                Stage = stage.ToString(),
                EntityId = x.EntityId,
                Code = x.Code,
                Message = Clip(x.Message, 300),
            }));
        }

        private HirehubStageProgress For(HirehubSyncStage stage) => stage switch
        {
            HirehubSyncStage.Users => Progress.Users,
            HirehubSyncStage.Candidates => Progress.Candidates,
            HirehubSyncStage.Jobs => Progress.Jobs,
            _ => Progress.Applications,
        };

        public void Fill(HirehubFullSyncResult result)
        {
            Update(HirehubSyncStage.Users, result.Users, finished: true);
            Update(HirehubSyncStage.Candidates, result.Candidates, finished: true);
            Update(HirehubSyncStage.Jobs, result.Jobs, finished: true);
            Update(HirehubSyncStage.Applications, result.JobApplications, finished: true);

            // A stage the run never reached (an earlier one aborted) did not start.
            if (result.Candidates.Total == 0 && result.Candidates.Planned == 0 && result.Users.Aborted) Progress.Candidates.Started = false;
            if (result.Jobs.Total == 0 && result.Jobs.Planned == 0 && (result.Users.Aborted || result.Candidates.Aborted)) Progress.Jobs.Started = false;
            if (result.JobApplications.Total == 0 && result.JobApplications.Planned == 0 && result.Aborted) Progress.Applications.Started = false;

            // The run is over: close whichever stage was last open, and drop times from stages that never began.
            var end = DateTime.UtcNow;
            foreach (var stage in new[] { Progress.Users, Progress.Candidates, Progress.Jobs, Progress.Applications })
            {
                if (!stage.Started)
                {
                    stage.StartedTimestamp = null;
                    stage.FinishedTimestamp = null;
                }
                else if (stage.StartedTimestamp is not null)
                {
                    stage.FinishedTimestamp ??= end;
                }
            }
        }
    }

    /// <summary>
    /// Writes progress back onto the run row for the Admin screen to poll: always when a stage
    /// starts, otherwise at most every couple of seconds.
    /// </summary>
    private sealed class RunProgressWriter(DataContext context, DbEntity.HirehubSyncRun run, RunTracker tracker) : IHirehubSyncProgress
    {
        private HirehubSyncStage? _lastStage;
        private DateTime _lastWriteUtc = DateTime.MinValue;

        public async Task Report(HirehubSyncStage stage, HirehubSyncResult result)
        {
            tracker.Update(stage, result, finished: false);

            var now = DateTime.UtcNow;
            if (_lastStage == stage && now - _lastWriteUtc < s_progressInterval) return;

            _lastStage = stage;
            _lastWriteUtc = now;
            run.Stage = stage.ToString();
            run.ResultJson = JsonSerializer.Serialize(tracker.Progress, s_json);
            await context.SaveChangesAsync();
        }
    }
}
