using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Nullref.LocumTenens.Integrations.Hirehub.ServiceInstallers;

namespace Nullref.LocumTenens.Integrations.Hirehub.Tests.Services;

public class HirehubInstallerTests
{
    private static ServiceProvider Build(Dictionary<string, string?> values)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var services = new ServiceCollection();
        services.AddLogging();
        new HirehubInstaller().InstallServices(services, configuration);
        return services.BuildServiceProvider();
    }

    [Fact]
    public void InstallServices_NothingConfigured_StillResolvesAClient_AndTheIntegrationIsOff()
    {
        // Act
        using var provider = Build([]);

        // Assert
        Assert.NotNull(provider.GetRequiredService<IHireHubIntegrationClient>());
        Assert.False(provider.GetRequiredService<HirehubSettings>().IsConfigured);
    }

    [Fact]
    public void InstallServices_ConfiguredSection_IsBoundToTheSettings()
    {
        // Act
        using var provider = Build(new()
        {
            ["Hirehub:Enabled"] = "true",
            ["Hirehub:ApiToken"] = "hh_abc",
            ["Hirehub:BaseUrl"] = "http://localhost:56190",
            ["Hirehub:PostJobsToCareerSite"] = "true",
        });

        // Assert
        var settings = provider.GetRequiredService<HirehubSettings>();
        Assert.True(settings.IsConfigured);
        Assert.True(settings.PostJobsToCareerSite);
        Assert.Equal("http://localhost:56190", settings.BaseUrl);
        Assert.NotNull(provider.GetRequiredService<IHireHubIntegrationClient>());
    }

    [Fact]
    public void InstallServices_UnparseableBaseUrl_FallsBackToTheDefaultInsteadOfFailingAtStartup()
    {
        // Act
        using var provider = Build(new() { ["Hirehub:BaseUrl"] = "not a url", ["Hirehub:ApiToken"] = "hh_abc" });

        // Assert
        Assert.NotNull(provider.GetRequiredService<IHireHubIntegrationClient>());
    }

    [Theory]
    [InlineData(false, "hh_x", "https://integration.hirehub.cc", false)]
    [InlineData(true, "", "https://integration.hirehub.cc", false)]
    [InlineData(true, "hh_x", "nope", false)]
    [InlineData(true, "hh_x", "https://integration.hirehub.cc", true)]
    public void IsConfigured_NeedsTheSwitchATokenAndAUrl(bool enabled, string token, string url, bool expected)
        => Assert.Equal(expected, new HirehubSettings { Enabled = enabled, ApiToken = token, BaseUrl = url }.IsConfigured);
}
