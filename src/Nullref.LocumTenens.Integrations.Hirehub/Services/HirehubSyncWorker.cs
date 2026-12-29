using Microsoft.Extensions.Hosting;

namespace Nullref.LocumTenens.Integrations.Hirehub.Services;

/// <summary>
/// Runs the syncs site admins queue. There is no scheduler elsewhere in this solution, so this is
/// the one hosted service: it polls for a queued <c>HirehubSyncRun</c>, runs it in its own scope and
/// goes back to sleep, and when nothing is queued it asks <see cref="IHirehubSyncRunService.QueueScheduled"/>
/// whether an automatic sync is due. Polling a table once every few seconds is cheap, and a database row survives a
/// restart where an in-memory queue would not.
/// </summary>
/// <remarks>
/// Written for a single API instance (the deployment has one): two instances polling the same table
/// could claim the same run.
/// </remarks>
public sealed class HirehubSyncWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly ILogger _logger;

    public HirehubSyncWorker(IServiceScopeFactory scopes, ILoggerFactory loggerFactory)
    {
        _scopes = scopes.ThrowIfArgumentNull();
        _logger = loggerFactory.ThrowIfArgumentNull().CreateLogger<HirehubSyncWorker>();
    }

    /// <summary>How long to sleep when there is nothing queued.</summary>
    internal TimeSpan PollInterval { get; set; } = TimeSpan.FromSeconds(3);

    /// <summary>How long to back off after a failed poll (a database that is down or not migrated).</summary>
    internal TimeSpan FailureBackoff { get; set; } = TimeSpan.FromSeconds(30);

    /// <summary>How often an idle worker asks whether an automatic sync is due.</summary>
    internal TimeSpan AutoSyncCheckInterval { get; set; } = TimeSpan.FromSeconds(30);

    private DateTime _nextAutoSyncCheckUtc = DateTime.MinValue;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Let host startup finish before touching the database.
        await Task.Yield();

        await Starting();

        while (!stoppingToken.IsCancellationRequested)
        {
            var delay = PollInterval;
            try
            {
                // Straight back for the next one when this one ran (or an automatic sync was just
                // queued); sleep when the queue was empty and nothing is due.
                if (await RunNext() || await QueueScheduled()) delay = TimeSpan.Zero;
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                _logger.LogWarning(exception, "The HireHub sync worker could not poll for work; trying again in {Seconds}s.", FailureBackoff.TotalSeconds);
                delay = FailureBackoff;
            }

            try
            {
                if (delay > TimeSpan.Zero) await Task.Delay(delay, stoppingToken);
            }
            catch (OperationCanceledException)
            {
                break;
            }
        }
    }

    /// <summary>Claims and runs one queued sync; false when there was none.</summary>
    internal async Task<bool> RunNext()
    {
        await using var scope = _scopes.CreateAsyncScope();
        var runs = scope.ServiceProvider.GetRequiredService<IHirehubSyncRunService>();
        if (await runs.ClaimNext() is not { } runId) return false;

        await runs.Run(runId);
        return true;
    }

    /// <summary>
    /// Asks the run service to queue an automatic sync if one is due. Looked at no more often than
    /// <see cref="AutoSyncCheckInterval"/>, however briskly the loop polls; true when one was queued.
    /// </summary>
    internal async Task<bool> QueueScheduled()
    {
        var now = DateTime.UtcNow;
        if (now < _nextAutoSyncCheckUtc) return false;
        _nextAutoSyncCheckUtc = now + AutoSyncCheckInterval;

        await using var scope = _scopes.CreateAsyncScope();
        var runs = scope.ServiceProvider.GetRequiredService<IHirehubSyncRunService>();
        return await runs.QueueScheduled() is not null;
    }

    private async Task Starting()
    {
        try
        {
            await using var scope = _scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<IHirehubSyncRunService>().RecoverInterrupted();
            await scope.ServiceProvider.GetRequiredService<IHirehubConnectionService>().Load();
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            _logger.LogWarning(exception, "The HireHub sync worker could not recover its state at startup.");
        }
    }
}
