using Microsoft.Extensions.DependencyInjection;
using Nullref.Common.ModelBases;
using Nullref.HireHub.IntegrationApi.ApiClient;
using Nullref.LocumTenens.DataStorage.Services.Core;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Auth.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Clinician.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.FacilityUser.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Job.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.JobApplication.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Message.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.SavedSearch.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Resolvers;
using Nullref.LocumTenens.Infrastructure;
using Nullref.LocumTenens.Integrations.Hirehub.Services;

namespace Nullref.LocumTenens.WebsiteApi.Tests;

/// <summary>
/// Composition-root checks: every service a controller asks for can actually be built.
/// </summary>
/// <remarks>
/// Registration here is by attribute — <c>[ScopedLifetime]</c> discovered by
/// <c>InstallServicesAllAssemblies</c> — which means a missing attribute on a new service is not a
/// compile error. It is a runtime failure on the first request that touches it, in production, at
/// the exact moment nobody is looking at the logs. Resolving each one at test time turns that into
/// a red build instead.
/// </remarks>
public class ServiceInstallerTests : IClassFixture<CustomWebApplicationFactory>
{
    private readonly CustomWebApplicationFactory _factory;

    public ServiceInstallerTests(CustomWebApplicationFactory factory)
    {
        _factory = factory;
    }

    public static TheoryData<Type> RegisteredServices =>
    [
        typeof(IServiceConfiguration),
        typeof(ITokenService),
        typeof(IClinicianService),
        typeof(IFacilityService),
        typeof(IFacilityUserService),
        typeof(IJobService),
        typeof(IJobApplicationService),
        typeof(IMessageService),
        typeof(ISavedSearchService),
        typeof(IStaticDataService),
        typeof(IDisciplineResolver),
        typeof(ISpecialtyResolver),
        typeof(IStateResolver),
        typeof(IRegionResolver),
        typeof(IJobTypeResolver),
    ];

    [Theory]
    [MemberData(nameof(RegisteredServices))]
    public void EveryServiceResolves(Type serviceType)
    {
        using var scope = _factory.Services.CreateScope();

        var resolved = scope.ServiceProvider.GetService(serviceType);

        Assert.NotNull(resolved);
    }

    /// <summary>
    /// The HireHub integration: <c>Include&lt;HirehubSyncService&gt;()</c> is what brings its assembly in,
    /// and the integration is off (the client still resolvable) until a token is saved.
    /// </summary>
    [Fact]
    public void TheHirehubIntegrationResolves_AndIsOffByDefault()
    {
        using var scope = _factory.Services.CreateScope();
        var provider = scope.ServiceProvider;

        Assert.NotNull(provider.GetRequiredService<IHirehubSyncService>());
        Assert.NotNull(provider.GetRequiredService<IHirehubJobService>());
        Assert.NotNull(provider.GetRequiredService<IHirehubClinicianService>());
        Assert.NotNull(provider.GetRequiredService<IHirehubApplicationService>());
        Assert.NotNull(provider.GetRequiredService<IHirehubConnectionService>());
        Assert.NotNull(provider.GetRequiredService<IHireHubIntegrationClient>());
        Assert.False(provider.GetRequiredService<HirehubSettings>().IsConfigured);
    }

    /// <summary>
    /// The caller context has to be one object per request under both of its shapes. Two separate
    /// registrations would hand out two instances, the middleware would write the user id on one,
    /// every service would read the other, and every authenticated request would look anonymous —
    /// silently, and only in production.
    /// </summary>
    [Fact]
    public void TheUserContextIsOneInstancePerScope_UnderBothShapes()
    {
        using var scope = _factory.Services.CreateScope();

        var concrete = scope.ServiceProvider.GetRequiredService<UserContextModel>();
        var byInterface = scope.ServiceProvider.GetRequiredService<IUserContextService>();

        Assert.Same(concrete, byInterface);
    }

    [Fact]
    public void EachScopeGetsItsOwnUserContext()
    {
        using var first = _factory.Services.CreateScope();
        using var second = _factory.Services.CreateScope();

        Assert.NotSame(
            first.ServiceProvider.GetRequiredService<IUserContextService>(),
            second.ServiceProvider.GetRequiredService<IUserContextService>());
    }
}
