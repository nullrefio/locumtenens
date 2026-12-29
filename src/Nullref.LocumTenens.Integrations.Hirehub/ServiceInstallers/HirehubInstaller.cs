using Nullref.LocumTenens.Integrations.Hirehub.Services;

namespace Nullref.LocumTenens.Integrations.Hirehub.ServiceInstallers;

/// <summary>
/// Binds the <c>Hirehub</c> section to <see cref="HirehubSettings"/>, and registers the generated
/// <see cref="IHireHubIntegrationClient"/> (behind <c>IHttpClientFactory</c>), the secret protector
/// the stored token is encrypted with, and the background worker that runs queued syncs. Found by
/// <c>InstallServicesAllAssemblies</c> once the host includes this assembly
/// (<c>.Include&lt;HirehubSyncService&gt;()</c>), which is also what registers the services.
/// </summary>
public sealed class HirehubInstaller : IServiceInstaller
{
    public void InstallServices(
        IServiceCollection services,
        IConfiguration configuration,
        Dictionary<string, string> bag,
        params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        var settings = configuration.GetSection("Hirehub").Get<HirehubSettings>() ?? new HirehubSettings();
        services.AddSingleton(settings);

        // The token a site admin saves is encrypted with a key derived from the JWT signing key (see
        // SecretProtector). Resolved lazily so a host without one - the installer tests - still builds.
        services.AddSingleton<ISecretProtector>(sp => new SecretProtector(sp.GetRequiredService<JwtSettings>().SigningKey));

        services.AddHttpClient(HirehubClientFactory.HttpClientName, client => client.Timeout = TimeSpan.FromSeconds(60));
        services.AddSingleton<IHirehubClientFactory, HirehubClientFactory>();

        // Scoped, so a request or a sync run built after the admin saves a token uses the new one.
        services.AddScoped(sp => sp.GetRequiredService<IHirehubClientFactory>().Create());

        services.AddHostedService<HirehubSyncWorker>();
    }
}
