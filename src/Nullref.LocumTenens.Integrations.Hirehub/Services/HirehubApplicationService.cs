namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

public interface IHirehubApplicationService
{
    /// <summary>
    /// Translates <paramref name="application"/> into a HireHub application and submits it (as a batch
    /// of one: the Integration API has no single-item write). Call it
    /// after the application has been saved. The application is read again from the database so the
    /// clinician's profile and licenses are on hand for the supplemental answers. HireHub takes an
    /// application once; a repeat comes back <see cref="HirehubPushOutcome.Unchanged"/>. A withdrawn
    /// application is also withdrawn in HireHub.
    /// </summary>
    /// <param name="application">The saved application.</param>
    /// <param name="pushDependencies">
    /// Push the job and the clinician first, so the application can never point at one HireHub has
    /// not seen. A sync turns this off because it has already done both.
    /// </param>
    Task<HirehubPushResult> Push(DbEntity.JobApplication application, bool pushDependencies = true);

    Task<HirehubPushResult> Push(Guid applicationId, bool pushDependencies = true);

    /// <summary>
    /// Submits every application, or only those created or changed at or after
    /// <paramref name="since"/> (UTC). Run it after the job and candidate syncs.
    /// </summary>
    Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null);
}

[ScopedLifetime]
public sealed class HirehubApplicationService : HirehubServiceBase, IHirehubApplicationService
{
    private readonly IHirehubJobService _jobs;
    private readonly IHirehubClinicianService _clinicians;

    public HirehubApplicationService(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        IHireHubIntegrationClient client,
        IHirehubJobService jobs,
        IHirehubClinicianService clinicians)
        : base(loggerFactory, context, settings, client)
    {
        _jobs = jobs.ThrowIfArgumentNull();
        _clinicians = clinicians.ThrowIfArgumentNull();
    }

    public Task<HirehubPushResult> Push(DbEntity.JobApplication application, bool pushDependencies = true)
    {
        application.ThrowIfArgumentNull();
        return Push(application.Id, pushDependencies);
    }

    public Task<HirehubPushResult> Push(Guid applicationId, bool pushDependencies = true)
        => Execute(applicationId, HirehubExternalId.For(applicationId), async () =>
        {
            var application = await _context.JobApplication.AsNoTracking().WithHirehubIncludes().FirstOrDefaultAsync(x => x.Id == applicationId);
            var licenses = application is null
                ? Array.Empty<DbEntity.ClinicianStateLicense>().ToLookup(x => x.ClinicianId)
                : await _context.LicensesFor([application.ClinicianId]);
            return await PushOne(applicationId, application, licenses, pushDependencies);
        });

    public async Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null)
    {
        if (!_settings.IsConfigured) return NotConfigured();

        var query = _context.JobApplication.AsNoTracking()
            .Where(x => x.Job.Status != JobStatusConstants.Draft && x.Clinician.IsActive);
        if (since is { } from)
        {
            query = query.Where(x => x.ModifiedTimestamp >= from || x.CreatedTimestamp >= from);
        }

        var ids = await query.OrderBy(x => x.CreatedTimestamp).Select(x => x.Id).ToListAsync();

        // One license query per chunk, not per application. The loader below fills this in before the
        // chunk's applications are pushed.
        ILookup<Guid, DbEntity.ClinicianStateLicense> licenses = Array.Empty<DbEntity.ClinicianStateLicense>().ToLookup(x => x.ClinicianId);

        return await SyncAllBatched(
            HirehubSyncStage.Applications,
            ids,
            async chunk =>
            {
                var applications = await _context.JobApplication.AsNoTracking().WithHirehubIncludes().Where(x => chunk.Contains(x.Id)).OrderBy(x => x.CreatedTimestamp).ToListAsync();
                licenses = await _context.LicensesFor(applications.Select(x => x.ClinicianId));
                return applications;
            },
            applications => PushBatch(applications, licenses),
            ApplicationClientExtensions.MaxBatchSize,
            progress);
    }

    /// <summary>
    /// One application through the batch routes as a batch of one, after its job and clinician when
    /// <paramref name="pushDependencies"/> asks for it.
    /// </summary>
    private async Task<HirehubPushResult> PushOne(
        Guid applicationId,
        DbEntity.JobApplication? application,
        ILookup<Guid, DbEntity.ClinicianStateLicense> licenses,
        bool pushDependencies)
    {
        var externalId = HirehubExternalId.For(applicationId);
        if (application is null)
        {
            return HirehubPushResult.Failed(applicationId, externalId, $"Application {applicationId} was not found.", "entity_not_found");
        }

        if (pushDependencies)
        {
            var job = await _jobs.Push(application.Job);
            if (!job.Succeeded || job.Outcome == HirehubPushOutcome.Skipped)
            {
                return DependencyProblem(applicationId, externalId, "job", job);
            }

            var clinician = await _clinicians.Push(application.Clinician);
            if (!clinician.Succeeded || clinician.Outcome == HirehubPushOutcome.Skipped)
            {
                return DependencyProblem(applicationId, externalId, "clinician", clinician);
            }
        }

        return (await PushBatch([application], licenses))[0];
    }

    /// <summary>
    /// One <c>POST /applications:batch</c> for <paramref name="applications"/> (already loaded, with
    /// their clinicians' <paramref name="licenses"/>), then one <c>POST /applications:withdraw</c> for
    /// the withdrawn ones HireHub does not already show as withdrawn.
    /// </summary>
    private async Task<IReadOnlyList<HirehubPushResult>> PushBatch(
        IReadOnlyList<DbEntity.JobApplication> applications,
        ILookup<Guid, DbEntity.ClinicianStateLicense> licenses)
    {
        var now = DateTime.UtcNow;
        var pending = applications
            .Select((application, index) => (Index: index, Application: application, Item: application.ToHirehubModel(licenses[application.ClinicianId], now)))
            .ToList();

        var results = new HirehubPushResult[applications.Count];
        var statuses = new Dictionary<string, IntegrationApplicationStatusConstants?>(StringComparer.Ordinal);
        var sent = await ExecuteBatch(
            pending,
            x => (x.Application.Id, x.Item.ExternalId),
            async batch =>
            {
                var response = await _client.Applications.UpsertBatchAsync(
                    null, new BatchUpsertIntegrationApplicationsModel { Items = new Collection<BatchIntegrationApplicationItemModel>(batch.Select(x => x.Item).ToList()) });
                var answers = ByExternalId(response.Items, x => x.ExternalId);
                return (IReadOnlyList<HirehubPushResult>)batch.Select(x =>
                {
                    var entityId = x.Application.Id;
                    var externalId = x.Item.ExternalId;
                    if (!answers.TryGetValue(externalId, out var answer)) return MissingAnswer(entityId, externalId, "application");

                    statuses[externalId] = answer.Application?.Status;
                    return ToResult(entityId, externalId, answer.Status, answer.Error,
                        (created, _) => HirehubPushResult.Sent(entityId, externalId, answer.Application?.Id, created, applied: false));
                }).ToList();
            });

        for (var i = 0; i < pending.Count; i++)
        {
            results[i] = sent[i];
        }

        var withdrawals = pending
            .Where(x => x.Application.IsWithdrawn
                        && results[x.Index].Succeeded
                        && results[x.Index].Outcome != HirehubPushOutcome.Skipped
                        && statuses.GetValueOrDefault(x.Item.ExternalId) != IntegrationApplicationStatusConstants.Withdrawn)
            .ToList();
        if (withdrawals.Count > 0)
        {
            var withdrawn = await Withdraw(withdrawals);
            for (var i = 0; i < withdrawals.Count; i++)
            {
                var index = withdrawals[i].Index;
                // "Ignored": HireHub's application is already hired, rejected or withdrawn, so the upsert's answer stands.
                if (withdrawn[i].Outcome == HirehubPushOutcome.Unchanged) continue;

                results[index] = withdrawn[i].Succeeded
                    ? HirehubPushResult.Sent(withdrawn[i].EntityId, withdrawn[i].ExternalId, withdrawn[i].HirehubId ?? results[index].HirehubId, created: results[index].Outcome == HirehubPushOutcome.Created, applied: true)
                    : withdrawn[i];
            }
        }

        return results;
    }

    private Task<IReadOnlyList<HirehubPushResult>> Withdraw(
        List<(int Index, DbEntity.JobApplication Application, BatchIntegrationApplicationItemModel Item)> withdrawals)
        => ExecuteBatch(
            withdrawals,
            x => (x.Application.Id, x.Item.ExternalId),
            async batch =>
            {
                var response = await _client.Applications.WithdrawBatchAsync(
                    null,
                    new IntegrationApplicationWithdrawBatchModel
                    {
                        Items = new Collection<IntegrationApplicationWithdrawItemModel>(
                            batch.Select(x => new IntegrationApplicationWithdrawItemModel { ExternalId = x.Item.ExternalId, Reason = "Withdrawn by the clinician." }).ToList()),
                    });
                var answers = ByExternalId(response.Items, x => x.ExternalId);
                return (IReadOnlyList<HirehubPushResult>)batch.Select(x =>
                {
                    var entityId = x.Application.Id;
                    var externalId = x.Item.ExternalId;
                    return answers.TryGetValue(externalId, out var answer)
                        ? ToResult(entityId, externalId, answer.Status, answer.Error,
                            (_, applied) => HirehubPushResult.Sent(entityId, externalId, answer.Application?.Id, created: false, applied))
                        : MissingAnswer(entityId, externalId, "withdrawal");
                }).ToList();
            });

    private static HirehubPushResult DependencyProblem(Guid applicationId, string externalId, string kind, HirehubPushResult dependency)
    {
        var message = $"The application's {kind} was not sent to HireHub: {dependency.Message}";
        return dependency.Succeeded
            ? HirehubPushResult.Skipped(applicationId, externalId, message)
            : HirehubPushResult.Failed(applicationId, externalId, message, dependency.Code, dependency.IsFatal);
    }
}
