using Nullref.LocumTenens.Infrastructure;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.RateBenchmark.Services;

namespace Nullref.LocumTenens.WebsiteApi.HostedServices;

/// <summary>
/// Builds the daily Rate Benchmarks snapshot. This solution has no scheduler (Hangfire is a recorded
/// deviation from standards.md), so — like <c>HirehubSyncWorker</c> — it is a hosted service: it runs
/// once at startup if today has no snapshot yet (a fresh database, or the API was down at the usual
/// hour), then once a day at <see cref="RateBenchmarkSettings.SnapshotHourUtc"/>, and prunes snapshots
/// past the retention window in the same pass.
/// </summary>
/// <remarks>
/// Written for a single API instance, which is how the site deploys: two instances would both compute
/// the day, and since a day's snapshot is rewritten rather than appended that is wasteful, not wrong.
/// Never throws out of the loop — a failed run is logged and tried again after <see cref="FailureBackoff"/>.
/// </remarks>
public sealed class RateSnapshotWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly RateBenchmarkSettings _settings;
    private readonly ILogger _logger;

    public RateSnapshotWorker(IServiceScopeFactory scopes, RateBenchmarkSettings settings, ILoggerFactory loggerFactory)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = loggerFactory.CreateLogger<RateSnapshotWorker>();
    }

    /// <summary>How long to wait after a failed run before trying again.</summary>
    internal TimeSpan FailureBackoff { get; set; } = TimeSpan.FromMinutes(10);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.SnapshotWorkerEnabled) return;

        // Let host startup finish before touching the database.
        await Task.Yield();

        var delay = TimeSpan.Zero;
        var first = true;

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                if (delay > TimeSpan.Zero) await Task.Delay(delay, stoppingToken);

                var now = DateTime.UtcNow;
                if (!first || !await HasSnapshotFor(now.Date))
                    await RunOnce(now.Date);

                first = false;
                delay = NextRunAfter(DateTime.UtcNow, _settings.SnapshotHourUtc) - DateTime.UtcNow;
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The pay snapshot job failed; trying again in {Minutes} minutes.", FailureBackoff.TotalMinutes);
                delay = FailureBackoff;
            }
        }
    }

    /// <summary>The next occurrence of <paramref name="hourUtc"/> strictly after <paramref name="now"/>.</summary>
    internal static DateTime NextRunAfter(DateTime now, int hourUtc)
    {
        var candidate = now.Date.AddHours(Math.Clamp(hourUtc, 0, 23));
        return candidate > now ? candidate : candidate.AddDays(1);
    }

    private async Task<bool> HasSnapshotFor(DateTime day)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var context = scope.ServiceProvider.GetRequiredService<DataContext>();
        return await context.PayRateSnapshot.AnyAsync(x => x.SnapshotDate == day);
    }

    private async Task RunOnce(DateTime day)
    {
        await using var scope = _scopes.CreateAsyncScope();
        var service = scope.ServiceProvider.GetRequiredService<IRateSnapshotService>();
        await service.ComputeSnapshot(day);
        await service.PruneOld(day);
    }
}
