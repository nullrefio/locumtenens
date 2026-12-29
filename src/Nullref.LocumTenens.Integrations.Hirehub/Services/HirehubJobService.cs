namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

public interface IHirehubJobService
{
    /// <summary>
    /// Translates <paramref name="job"/> into HireHub's job and upserts it (as a batch of one: the
    /// Integration API has no single-item write). Call it after the job has been saved. A job whose lookups (discipline, specialty, state, ...) are not loaded is
    /// read again from the database first; a draft is never sent.
    /// </summary>
    Task<HirehubPushResult> Push(DbEntity.Job job);

    Task<HirehubPushResult> Push(Guid jobId);

    /// <summary>
    /// Pushes every non-draft job, or only those created or changed at or after
    /// <paramref name="since"/> (UTC), through HireHub's batch route: up to
    /// <see cref="HirehubSettings.SyncBatchSize"/> jobs (and never more than HireHub's 250) per
    /// request. Safe to repeat: HireHub ignores a payload older than the one it holds.
    /// </summary>
    Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null);
}

[ScopedLifetime]
public sealed class HirehubJobService : HirehubServiceBase, IHirehubJobService
{
    public HirehubJobService(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        IHireHubIntegrationClient client)
        : base(loggerFactory, context, settings, client)
    {
    }

    public Task<HirehubPushResult> Push(DbEntity.Job job)
    {
        job.ThrowIfArgumentNull();
        return Execute(job.Id, HirehubExternalId.For(job.Id), async () =>
        {
            var loaded = job.IsLoadedForHirehub()
                ? job
                : await _context.Job.AsNoTracking().WithHirehubIncludes().FirstOrDefaultAsync(x => x.Id == job.Id);
            return await PushOne(job.Id, loaded);
        });
    }

    public Task<HirehubPushResult> Push(Guid jobId)
        => Execute(jobId, HirehubExternalId.For(jobId), async () =>
            await PushOne(jobId, await _context.Job.AsNoTracking().WithHirehubIncludes().FirstOrDefaultAsync(x => x.Id == jobId)));

    public async Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null)
    {
        if (!_settings.IsConfigured) return NotConfigured();

        var query = _context.Job.AsNoTracking().Where(x => x.Status != JobStatusConstants.Draft);
        if (since is { } from)
        {
            query = query.Where(x => x.ModifiedTimestamp >= from || x.CreatedTimestamp >= from);
        }

        var ids = await query.OrderBy(x => x.CreatedTimestamp).Select(x => x.Id).ToListAsync();
        return await SyncAllBatched(
            HirehubSyncStage.Jobs,
            ids,
            chunk => _context.Job.AsNoTracking().WithHirehubIncludes().Where(x => chunk.Contains(x.Id)).OrderBy(x => x.CreatedTimestamp).ToListAsync(),
            PushBatch,
            JobClientExtensions.MaxBatchSize,
            progress);
    }

    /// <summary>
    /// One <c>POST /jobs:batch</c> for <paramref name="jobs"/> (already loaded). Drafts are skipped
    /// without being sent. Jobs HireHub refuses only because their recruiter is unknown or inactive
    /// are sent once more, together, without the recruiter - as <see cref="PushLoaded"/> does for a
    /// single job.
    /// </summary>
    private async Task<IReadOnlyList<HirehubPushResult>> PushBatch(IReadOnlyList<DbEntity.Job> jobs)
    {
        var results = new HirehubPushResult[jobs.Count];
        var pending = new List<(int Index, DbEntity.Job Job, BatchIntegrationJobItemModel Item)>();
        for (var i = 0; i < jobs.Count; i++)
        {
            var job = jobs[i];
            var externalId = HirehubExternalId.For(job.Id);
            var item = job.ToHirehubModel(_settings);
            if (item is null)
            {
                results[i] = HirehubPushResult.Skipped(job.Id, externalId, "A draft job is not sent to HireHub.");
                continue;
            }

            pending.Add((i, job, item));
        }

        await SendBatch(pending, results);

        var withoutRecruiter = pending
            .Where(x => results[x.Index] is { Outcome: HirehubPushOutcome.Failed, Code: "user_not_found" or "user_inactive" }
                        && x.Item.ExternalRecruiterUserId is not null)
            .ToList();
        foreach (var (_, job, item) in withoutRecruiter)
        {
            // The creating seat is not in HireHub (its push failed, or it was never synced). The job
            // matters more than naming its recruiter: send it again without one.
            _logger.LogInformation("HireHub does not know recruiter {Recruiter} of job {JobId}; sending the job without one.", item.ExternalRecruiterUserId, job.Id);
            item.ExternalRecruiterUserId = null;
        }

        await SendBatch(withoutRecruiter, results);
        return results;
    }

    private async Task SendBatch(
        List<(int Index, DbEntity.Job Job, BatchIntegrationJobItemModel Item)> pending,
        HirehubPushResult[] results)
    {
        if (pending.Count == 0) return;

        var sent = await ExecuteBatch(
            pending,
            x => (x.Job.Id, x.Item.ExternalId),
            async batch =>
            {
                var response = await _client.Jobs.UpsertBatchAsync(null, new BatchUpsertIntegrationJobsModel { Items = new Collection<BatchIntegrationJobItemModel>(batch.Select(x => x.Item).ToList()) });
                return ToResults(batch, response);
            });

        for (var i = 0; i < pending.Count; i++)
        {
            results[pending[i].Index] = sent[i];
        }
    }

    /// <summary>One result per job of the batch, matched to HireHub's per-item answers by external id.</summary>
    private static IReadOnlyList<HirehubPushResult> ToResults(
        IReadOnlyList<(int Index, DbEntity.Job Job, BatchIntegrationJobItemModel Item)> batch,
        IntegrationJobBatchResultModel response)
    {
        var answers = ByExternalId(response.Items, x => x.ExternalId);
        return batch.Select(x =>
        {
            var entityId = x.Job.Id;
            var externalId = x.Item.ExternalId;
            return answers.TryGetValue(externalId, out var answer)
                ? ToResult(entityId, externalId, answer.Status, answer.Error,
                    (created, applied) => HirehubPushResult.Sent(entityId, externalId, answer.Job?.Id, created, applied))
                : MissingAnswer(entityId, externalId, "job");
        }).ToList();
    }

    /// <summary>A single job goes through the batch route as a batch of one.</summary>
    private async Task<HirehubPushResult> PushOne(Guid jobId, DbEntity.Job? job)
        => job is null
            ? HirehubPushResult.Failed(jobId, HirehubExternalId.For(jobId), $"Job {jobId} was not found.", "entity_not_found")
            : (await PushBatch([job]))[0];
}
