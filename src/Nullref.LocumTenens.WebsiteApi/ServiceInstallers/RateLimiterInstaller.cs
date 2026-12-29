using System.Reflection;
using System.Threading.RateLimiting;
using Nullref.Common.DependencyInjection;

namespace Nullref.LocumTenens.WebsiteApi.ServiceInstallers;

public class RateLimiterInstaller : IServiceInstaller
{
    /// <summary>
    /// Named policy for the anonymous <c>POST licensing/evaluate</c>: per-IP fixed window, sized by
    /// <see cref="RateLimiterSettings.LicensingEvaluatePermitLimit"/> and
    /// <see cref="RateLimiterSettings.LicensingEvaluateWindowSeconds"/>. Applied with
    /// <c>[EnableRateLimiting]</c>; it runs in addition to the global limiter, not instead of it.
    /// </summary>
    public const string LicensingEvaluatePolicy = "licensing-evaluate";

    /// <summary>
    /// Named policy for the anonymous <c>pay/*</c> reads (benchmark, trend, calculator, per diem): per-IP
    /// fixed window, sized by <see cref="RateLimiterSettings.PayBenchmarkPermitLimit"/> and
    /// <see cref="RateLimiterSettings.PayBenchmarkWindowSeconds"/>. Runs in addition to the global limiter.
    /// </summary>
    public const string PayBenchmarkPolicy = "pay-benchmark";

    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        var settings = configuration.GetSection("RateLimiting").Get<RateLimiterSettings>() ?? new RateLimiterSettings();

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

            options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PermitLimit,
                        Window = TimeSpan.FromSeconds(settings.WindowSeconds),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = settings.QueueLimit,
                    }));

            options.AddPolicy(LicensingEvaluatePolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.LicensingEvaluatePermitLimit,
                        Window = TimeSpan.FromSeconds(settings.LicensingEvaluateWindowSeconds),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = settings.QueueLimit,
                    }));

            options.AddPolicy(PayBenchmarkPolicy, httpContext =>
                RateLimitPartition.GetFixedWindowLimiter(
                    partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                    factory: _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = settings.PayBenchmarkPermitLimit,
                        Window = TimeSpan.FromSeconds(settings.PayBenchmarkWindowSeconds),
                        QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                        QueueLimit = settings.QueueLimit,
                    }));
        });
    }
}

public class RateLimiterSettings
{
    public int PermitLimit { get; set; } = 100;
    public int WindowSeconds { get; set; } = 60;
    public int QueueLimit { get; set; } = 0;

    /// <summary>Requests per IP per window on <c>POST licensing/evaluate</c> (the named <c>licensing-evaluate</c> policy).</summary>
    public int LicensingEvaluatePermitLimit { get; set; } = 20;

    public int LicensingEvaluateWindowSeconds { get; set; } = 60;

    /// <summary>Requests per IP per window on the anonymous <c>pay/*</c> reads (the named <c>pay-benchmark</c> policy).</summary>
    public int PayBenchmarkPermitLimit { get; set; } = 60;

    public int PayBenchmarkWindowSeconds { get; set; } = 60;
}
