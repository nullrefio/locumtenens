namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

/// <summary>
/// What the four push services share: the kill switch, and turning every way a call to HireHub
/// can go wrong into a <see cref="HirehubPushResult"/> instead of an exception. The caller is a
/// job or profile save that must not fail because an outside system is down.
/// </summary>
public abstract class HirehubServiceBase : LoggerContainer
{
    private static readonly HashSet<string> s_fatalCodes =
    [
        "token_not_bound_to_client",
        "integration_client_inactive",
        "too_many_failed_authentications",
        "rate_limit_exceeded",
    ];

    protected readonly DataContext _context;
    protected readonly HirehubSettings _settings;
    protected readonly IHireHubIntegrationClient _client;

    private DateTime _nextCallAtUtc = DateTime.MinValue;

    /// <summary>
    /// True while a sync is running through this instance. A sync is a background job, so it may
    /// pace itself and wait out HireHub's 429 (<c>Retry-After</c>); a push made while a person is
    /// saving a record must answer promptly and never does either.
    /// </summary>
    protected bool IsSyncing { get; private set; }

    protected HirehubServiceBase(
        ILoggerFactory loggerFactory,
        DataContext context,
        HirehubSettings settings,
        IHireHubIntegrationClient client)
        : base(loggerFactory)
    {
        _context = context.ThrowIfArgumentNull();
        _settings = settings.ThrowIfArgumentNull();
        _client = client.ThrowIfArgumentNull();
    }

    /// <summary>
    /// Runs <paramref name="call"/> unless the integration is off, and never lets it throw. While
    /// syncing it also keeps under HireHub's request limit: it spaces calls out and, on a 429,
    /// waits the <c>Retry-After</c> and tries the same record again.
    /// </summary>
    protected async Task<HirehubPushResult> Execute(Guid entityId, string externalId, Func<Task<HirehubPushResult>> call)
    {
        if (!_settings.IsConfigured)
        {
            return HirehubPushResult.Skipped(entityId, externalId, "The HireHub integration is disabled or not configured.");
        }

        var rateLimitRetries = 0;
        while (true)
        {
            try
            {
                await Pace();
                return await call();
            }
            catch (ApiException exception) when (exception.StatusCode == 429 && IsSyncing && rateLimitRetries < _settings.RateLimitRetries)
            {
                rateLimitRetries++;
                var wait = RetryAfter(exception);
                _logger.LogInformation(
                    "HireHub asked us to slow down ({ExternalId}); waiting {Seconds}s (attempt {Attempt} of {Max}).",
                    externalId, wait.TotalSeconds, rateLimitRetries, _settings.RateLimitRetries);
                await Task.Delay(wait);
            }
            catch (ApiException<IntegrationProblem> exception)
            {
                var problem = exception.Result;
                var message = $"{problem?.Code ?? exception.StatusCode.ToString()}: {problem?.Detail ?? problem?.Title ?? exception.Message}";
                return Failure(entityId, externalId, exception.StatusCode, problem?.Code, message, exception);
            }
            catch (ApiException exception)
            {
                return Failure(entityId, externalId, exception.StatusCode, null, $"HireHub answered {exception.StatusCode}.", exception);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "HireHub push of {ExternalId} failed.", externalId);
                return HirehubPushResult.Failed(entityId, externalId, $"HireHub could not be reached: {exception.Message}");
            }
        }
    }

    private async Task Pace()
    {
        if (!IsSyncing || _settings.SyncRequestsPerMinute <= 0) return;

        var interval = TimeSpan.FromMilliseconds(60_000d / _settings.SyncRequestsPerMinute);
        var now = DateTime.UtcNow;
        if (_nextCallAtUtc > now)
        {
            await Task.Delay(_nextCallAtUtc - now);
            now = DateTime.UtcNow;
        }

        _nextCallAtUtc = now + interval;
    }

    private TimeSpan RetryAfter(ApiException exception)
    {
        var seconds = 5d;
        if (exception.Headers is not null
            && exception.Headers.FirstOrDefault(x => string.Equals(x.Key, "Retry-After", StringComparison.OrdinalIgnoreCase)).Value?.FirstOrDefault() is { } header
            && double.TryParse(header, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var parsed))
        {
            seconds = parsed;
        }

        return TimeSpan.FromSeconds(Math.Clamp(seconds, 0, Math.Max(0, _settings.MaxRateLimitWaitSeconds)));
    }

    private HirehubPushResult Failure(Guid entityId, string externalId, int status, string? code, string message, ApiException exception)
    {
        var fatal = IsFatal(status, code);
        _logger.LogWarning(exception, "HireHub push of {ExternalId} failed ({Status} {Code}).", externalId, status, code);
        return HirehubPushResult.Failed(entityId, externalId, message, code ?? (status == 401 ? "unauthorized" : null), fatal);
    }

    /// <summary>Whether a failure would hit every record the same way (bad token, inactive client, rate limit).</summary>
    protected static bool IsFatal(int status, string? code)
        => status is 401 or 429 || (code is not null && s_fatalCodes.Contains(code));

    /// <summary>
    /// <see cref="Execute"/> for one request that carries many records (a HireHub <c>:batch</c> call).
    /// <paramref name="call"/> returns one result per item, in order. It never throws, and it paces
    /// and waits out a 429 exactly as <see cref="Execute"/> does. A request that fails as a whole
    /// (a 429 that outlasts the retries, a 5xx, an unreachable host) fails every item in it with the
    /// same reason, so the caller still has one result per record.
    /// </summary>
    protected async Task<IReadOnlyList<HirehubPushResult>> ExecuteBatch<T>(
        IReadOnlyList<T> items,
        Func<T, (Guid EntityId, string ExternalId)> identify,
        Func<IReadOnlyList<T>, Task<IReadOnlyList<HirehubPushResult>>> call)
    {
        List<HirehubPushResult> ForEach(Func<Guid, string, HirehubPushResult> make)
            => items.Select(item => { var (entityId, externalId) = identify(item); return make(entityId, externalId); }).ToList();

        if (!_settings.IsConfigured)
        {
            return ForEach((entityId, externalId) =>
                HirehubPushResult.Skipped(entityId, externalId, "The HireHub integration is disabled or not configured."));
        }

        var label = $"batch of {items.Count}";
        var rateLimitRetries = 0;
        while (true)
        {
            try
            {
                await Pace();
                return await call(items);
            }
            catch (ApiException exception) when (exception.StatusCode == 429 && IsSyncing && rateLimitRetries < _settings.RateLimitRetries)
            {
                rateLimitRetries++;
                var wait = RetryAfter(exception);
                _logger.LogInformation(
                    "HireHub asked us to slow down ({Label}); waiting {Seconds}s (attempt {Attempt} of {Max}).",
                    label, wait.TotalSeconds, rateLimitRetries, _settings.RateLimitRetries);
                await Task.Delay(wait);
            }
            catch (ApiException<IntegrationProblem> exception)
            {
                var problem = exception.Result;
                var message = $"{problem?.Code ?? exception.StatusCode.ToString()}: {problem?.Detail ?? problem?.Title ?? exception.Message}";
                _logger.LogWarning(exception, "HireHub push of {Label} failed ({Status} {Code}).", label, exception.StatusCode, problem?.Code);
                var fatal = IsFatal(exception.StatusCode, problem?.Code);
                return ForEach((entityId, externalId) =>
                    HirehubPushResult.Failed(entityId, externalId, message, problem?.Code ?? (exception.StatusCode == 401 ? "unauthorized" : null), fatal));
            }
            catch (ApiException exception)
            {
                _logger.LogWarning(exception, "HireHub push of {Label} failed ({Status}).", label, exception.StatusCode);
                var fatal = IsFatal(exception.StatusCode, null);
                return ForEach((entityId, externalId) =>
                    HirehubPushResult.Failed(entityId, externalId, $"HireHub answered {exception.StatusCode}.", exception.StatusCode == 401 ? "unauthorized" : null, fatal));
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "HireHub push of {Label} failed.", label);
                return ForEach((entityId, externalId) =>
                    HirehubPushResult.Failed(entityId, externalId, $"HireHub could not be reached: {exception.Message}"));
            }
        }
    }

    /// <summary>
    /// The pushed outcome of one item of a HireHub batch answer: <c>Created</c> and <c>Updated</c>
    /// are what they say, <c>Ignored</c> is a stale <c>SourceUpdatedAt</c> (or a create-once record
    /// HireHub already holds) and comes back <see cref="HirehubPushOutcome.Unchanged"/>, and
    /// <c>Failed</c> carries HireHub's own error code. <paramref name="sent"/> builds the success
    /// result from <c>(created, applied)</c>.
    /// </summary>
    protected static HirehubPushResult ToResult(
        Guid entityId,
        string externalId,
        IntegrationBatchItemStatusConstants status,
        IntegrationBatchErrorModel? error,
        Func<bool, bool, HirehubPushResult> sent)
        => status switch
        {
            IntegrationBatchItemStatusConstants.Created => sent(true, true),
            IntegrationBatchItemStatusConstants.Updated => sent(false, true),
            IntegrationBatchItemStatusConstants.Ignored => sent(false, false),
            _ => HirehubPushResult.Failed(
                entityId,
                externalId,
                $"{error?.Code ?? "failed"}: {error?.Message}",
                error?.Code,
                isFatal: IsFatal(error?.Status ?? 0, error?.Code)),
        };

    /// <summary>HireHub's per-item answers by external id (the first one wins for a repeated id).</summary>
    protected static Dictionary<string, T> ByExternalId<T>(IEnumerable<T> answers, Func<T, string> externalId)
    {
        var map = new Dictionary<string, T>(StringComparer.Ordinal);
        foreach (var answer in answers)
        {
            map.TryAdd(externalId(answer), answer);
        }

        return map;
    }

    protected static HirehubPushResult MissingAnswer(Guid entityId, string externalId, string kind)
        => HirehubPushResult.Failed(entityId, externalId, $"HireHub's batch answer had no result for this {kind}.", "missing_batch_result");

    /// <summary>
    /// Pushes every row in <paramref name="ids"/> in HireHub's batch requests (it takes writes only
    /// that way). Loads
    /// <see cref="HirehubSettings.SyncBatchSize"/> rows at a time (never more than
    /// <paramref name="maxBatchSize"/>, HireHub's limit per call, taken from the client's
    /// <c>MaxBatchSize</c>) and hands each loaded chunk to
    /// <paramref name="pushBatch"/> as ONE request, which returns one result per row. Stops after
    /// the first chunk that contains a fatal result; reports to <paramref name="progress"/> when the
    /// stage starts and after every chunk.
    /// </summary>
    protected async Task<HirehubSyncResult> SyncAllBatched<T>(
        HirehubSyncStage stage,
        List<Guid> ids,
        Func<Guid[], Task<List<T>>> load,
        Func<IReadOnlyList<T>, Task<IReadOnlyList<HirehubPushResult>>> pushBatch,
        int maxBatchSize,
        IHirehubSyncProgress? progress = null)
    {
        var result = new HirehubSyncResult { Planned = ids.Count };
        IsSyncing = true;
        try
        {
            await Report(progress, stage, result);
            foreach (var chunk in ids.Chunk(Math.Clamp(_settings.SyncBatchSize, 1, Math.Max(1, maxBatchSize))))
            {
                var rows = await load(chunk);
                if (rows.Count > 0)
                {
                    HirehubPushResult? fatal = null;
                    foreach (var pushed in await pushBatch(rows))
                    {
                        result.Add(pushed);
                        if (pushed.IsFatal) fatal ??= pushed;
                    }

                    if (fatal is not null)
                    {
                        result.Abort(fatal.Message);
                        await Report(progress, stage, result);
                        return result;
                    }
                }

                await Report(progress, stage, result);
            }

            return result;
        }
        finally
        {
            IsSyncing = false;
        }
    }

    private async Task Report(IHirehubSyncProgress? progress, HirehubSyncStage stage, HirehubSyncResult result)
    {
        if (progress is null) return;

        try
        {
            await progress.Report(stage, result);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            // Progress is a courtesy to whoever started the sync; losing an update must not stop the sync.
            _logger.LogWarning(exception, "Reporting HireHub sync progress for {Stage} failed.", stage);
        }
    }

    protected HirehubSyncResult NotConfigured()
    {
        var result = new HirehubSyncResult();
        result.Abort("The HireHub integration is disabled or not configured.");
        return result;
    }
}
