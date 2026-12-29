using Nullref.LocumTenens.DataStorage.Services.Core.Features.MarketIntel.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.NpiCheck.Services;
using Nullref.LocumTenens.Infrastructure;

namespace Nullref.LocumTenens.WebsiteApi.HostedServices;

/// <summary>
/// Keeps the NPI registry data fresh in the background: re-checks clinician NPIs whose last result is
/// older than 30 days and refreshes the stored market briefs. Runs once shortly after startup and
/// then every <see cref="NpiDataSettings.WorkerIntervalHours"/> hours. This is the only place that
/// waits on the slow registry briefs (about 17 seconds each), which is why no page request does.
/// </summary>
/// <remarks>
/// Written for a single API instance, like <c>RateSnapshotWorker</c>. Never throws out of the loop:
/// a failed pass is logged and tried again after <see cref="FailureBackoff"/>. An unreachable
/// registry is not a failure of the worker; the services skip quietly and keep what is stored.
/// </remarks>
public sealed class NpiRegistryWorker : BackgroundService
{
    private readonly IServiceScopeFactory _scopes;
    private readonly NpiDataSettings _settings;
    private readonly ILogger _logger;

    public NpiRegistryWorker(IServiceScopeFactory scopes, NpiDataSettings settings, ILoggerFactory loggerFactory)
    {
        _scopes = scopes;
        _settings = settings;
        _logger = loggerFactory.CreateLogger<NpiRegistryWorker>();
    }

    internal TimeSpan FailureBackoff { get; set; } = TimeSpan.FromMinutes(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!_settings.WorkerEnabled) return;

        await Task.Yield();
        var delay = TimeSpan.FromMinutes(2); // let startup and the first requests finish first

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await Task.Delay(delay, stoppingToken);
                await RunOnce();
                delay = TimeSpan.FromHours(Math.Max(1, _settings.WorkerIntervalHours));
            }
            catch (OperationCanceledException)
            {
                break;
            }
            catch (Exception exception)
            {
                _logger.LogWarning(exception, "The NPI registry refresh failed; trying again in {Minutes} minutes.", FailureBackoff.TotalMinutes);
                delay = FailureBackoff;
            }
        }
    }

    private async Task RunOnce()
    {
        await using var scope = _scopes.CreateAsyncScope();
        var check = scope.ServiceProvider.GetRequiredService<INpiCheckService>();
        var market = scope.ServiceProvider.GetRequiredService<IMarketIntelService>();

        var rechecked = await check.RecheckDue(_settings.RecheckBatchSize);
        var briefs = await market.RefreshBriefs(_settings.MaxBriefsPerRun, TimeSpan.FromDays(_settings.BriefStaleAfterDays));
        _logger.LogInformation("NPI registry refresh: {Rechecked} NPI results re-checked, {Briefs} market briefs refreshed.", rechecked, briefs);
    }
}
