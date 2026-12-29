namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

public interface IHirehubUserService
{
    /// <summary>
    /// Translates <paramref name="user"/> (a facility seat) into a HireHub staff user and upserts
    /// it (as a batch of one: the Integration API has no single-item write). <b>HireHub emails a new user a link to choose a password.</b> A deactivated seat that
    /// once signed in is deactivated in HireHub; a seat that was invited and never accepted is not
    /// sent. Call it after the seat has been saved.
    /// </summary>
    Task<HirehubPushResult> Push(DbEntity.FacilityUser user);

    Task<HirehubPushResult> Push(Guid facilityUserId);

    /// <summary>
    /// Pushes every seat (or only those created or changed at or after <paramref name="since"/>, UTC).
    /// Push users before jobs: a job may name its creating seat as its recruiter.
    /// </summary>
    Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null);
}

[ScopedLifetime]
public sealed class HirehubUserService : HirehubServiceBase, IHirehubUserService
{
    public HirehubUserService(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        IHireHubIntegrationClient client)
        : base(loggerFactory, context, settings, client)
    {
    }

    public Task<HirehubPushResult> Push(DbEntity.FacilityUser user)
    {
        user.ThrowIfArgumentNull();
        return Execute(user.Id, HirehubExternalId.For(user.Id), async () =>
        {
            var loaded = user.Facility is not null
                ? user
                : await _context.FacilityUser.AsNoTracking().WithHirehubIncludes().FirstOrDefaultAsync(x => x.Id == user.Id);
            return await PushOne(user.Id, loaded);
        });
    }

    public Task<HirehubPushResult> Push(Guid facilityUserId)
        => Execute(facilityUserId, HirehubExternalId.For(facilityUserId), async () =>
            await PushOne(facilityUserId, await _context.FacilityUser.AsNoTracking().WithHirehubIncludes().FirstOrDefaultAsync(x => x.Id == facilityUserId)));

    public async Task<HirehubSyncResult> Sync(DateTime? since = null, IHirehubSyncProgress? progress = null)
    {
        if (!_settings.IsConfigured) return NotConfigured();

        // A seat invited and never accepted has nothing to send (see UserExtensions.IsPendingInvitation).
        var query = _context.FacilityUser.AsNoTracking().Where(x => x.IsActive || x.LastLoginTimestamp != null);
        if (since is { } from)
        {
            query = query.Where(x => x.ModifiedTimestamp >= from || x.CreatedTimestamp >= from);
        }

        var ids = await query.OrderBy(x => x.CreatedTimestamp).Select(x => x.Id).ToListAsync();
        return await SyncAllBatched(
            HirehubSyncStage.Users,
            ids,
            chunk => _context.FacilityUser.AsNoTracking().WithHirehubIncludes().Where(x => chunk.Contains(x.Id)).OrderBy(x => x.CreatedTimestamp).ToListAsync(),
            PushBatch,
            UserClientExtensions.MaxBatchSize,
            progress);
    }

    /// <summary>A single seat goes through the batch routes as a batch of one.</summary>
    private async Task<HirehubPushResult> PushOne(Guid facilityUserId, DbEntity.FacilityUser? user)
        => user is null
            ? HirehubPushResult.Failed(facilityUserId, HirehubExternalId.For(facilityUserId), $"Facility user {facilityUserId} was not found.", "entity_not_found")
            : (await PushBatch([user]))[0];

    /// <summary>
    /// The seats of one chunk, already loaded: active ones through <c>POST /users:batch</c>, seats that
    /// were deactivated through <c>POST /users:deactivate</c>, and a seat still waiting on its
    /// invitation not at all (skipped).
    /// </summary>
    private async Task<IReadOnlyList<HirehubPushResult>> PushBatch(IReadOnlyList<DbEntity.FacilityUser> users)
    {
        var results = new HirehubPushResult[users.Count];
        var upserts = new List<(int Index, DbEntity.FacilityUser User, BatchIntegrationUserItemModel Item)>();
        var deactivations = new List<(int Index, DbEntity.FacilityUser User, string ExternalId)>();
        for (var i = 0; i < users.Count; i++)
        {
            var user = users[i];
            var externalId = HirehubExternalId.For(user.Id);
            if (user.IsPendingInvitation())
            {
                results[i] = HirehubPushResult.Skipped(user.Id, externalId, "A seat that has not accepted its invitation yet is not sent to HireHub.");
            }
            else if (!user.IsActive)
            {
                deactivations.Add((i, user, externalId));
            }
            else
            {
                upserts.Add((i, user, user.ToHirehubModel()));
            }
        }

        if (upserts.Count > 0)
        {
            var sent = await ExecuteBatch(
                upserts,
                x => (x.User.Id, x.Item.ExternalId),
                async batch =>
                {
                    var response = await _client.Users.UpsertBatchAsync(
                        null, new BatchUpsertIntegrationUsersModel { Items = new Collection<BatchIntegrationUserItemModel>(batch.Select(x => x.Item).ToList()) });
                    var answers = ByExternalId(response.Items, x => x.ExternalId);
                    return (IReadOnlyList<HirehubPushResult>)batch.Select(x =>
                    {
                        var entityId = x.User.Id;
                        var externalId = x.Item.ExternalId;
                        return answers.TryGetValue(externalId, out var answer)
                            ? ToResult(entityId, externalId, answer.Status, answer.Error,
                                (created, applied) => HirehubPushResult.Sent(entityId, externalId, answer.User?.UserId, created, applied, inviteSent: answer.User?.InviteSent ?? false))
                            : MissingAnswer(entityId, externalId, "user");
                    }).ToList();
                });

            for (var i = 0; i < upserts.Count; i++)
            {
                results[upserts[i].Index] = sent[i];
            }
        }

        if (deactivations.Count > 0)
        {
            var sent = await Deactivate(deactivations);
            for (var i = 0; i < deactivations.Count; i++)
            {
                results[deactivations[i].Index] = sent[i];
            }
        }

        return results;
    }

    /// <summary>
    /// Switches the HireHub accounts off. Deactivating never deletes, and a seat HireHub has never
    /// heard of (<c>user_not_found</c>) is simply not there to deactivate. One that is already
    /// inactive comes back unchanged.
    /// </summary>
    private Task<IReadOnlyList<HirehubPushResult>> Deactivate(List<(int Index, DbEntity.FacilityUser User, string ExternalId)> seats)
        => ExecuteBatch(
            seats,
            x => (x.User.Id, x.ExternalId),
            async batch =>
            {
                var response = await _client.Users.DeactivateBatchAsync(
                    null, new IntegrationUserActionBatchModel { Items = new Collection<IntegrationUserActionItemModel>(batch.Select(x => new IntegrationUserActionItemModel { ExternalId = x.ExternalId }).ToList()) });
                var answers = ByExternalId(response.Items, x => x.ExternalId);
                return (IReadOnlyList<HirehubPushResult>)batch.Select(x =>
                {
                    var entityId = x.User.Id;
                    if (!answers.TryGetValue(x.ExternalId, out var answer)) return MissingAnswer(entityId, x.ExternalId, "user");

                    return answer.Status == IntegrationBatchItemStatusConstants.Failed && answer.Error?.Code == "user_not_found"
                        ? HirehubPushResult.Skipped(entityId, x.ExternalId, "HireHub holds no such user, so there is nothing to deactivate.")
                        : ToResult(entityId, x.ExternalId, answer.Status, answer.Error,
                            (created, applied) => HirehubPushResult.Sent(entityId, x.ExternalId, answer.User?.UserId, created, applied));
                }).ToList();
            });
}
