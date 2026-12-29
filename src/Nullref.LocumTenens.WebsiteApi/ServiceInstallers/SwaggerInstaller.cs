using System.Reflection;
using Nullref.Common.DependencyInjection;
using Nullref.Common.SwaggerConfiguration;

namespace Nullref.LocumTenens.WebsiteApi.ServiceInstallers;

public class SwaggerInstaller : IServiceInstaller
{
    public void InstallServices(IServiceCollection services, IConfiguration configuration, Dictionary<string, string> bag, params Assembly[] assemblies)
        => InstallServices(services, configuration, assemblies);

    public void InstallServices(IServiceCollection services, IConfiguration configuration, params Assembly[] assemblies)
    {
        services.AddApiVersioning();
        services.AddVersionedApiExplorer(options =>
        {
            options.GroupNameFormat = "'v'VVV";
            options.SubstituteApiVersionInUrl = true;
        });

        services.Configure(new SwaggerInfo
        {
            Company = "LocumTenens",
            Title = "LocumTenens Jobs API",
            Description = "REST API for the LocumTenens two-sided job board: clinician job search and applications, facility posting and pipeline.",
            ContactUrl = "https://www.locumtenens.cc",
            CompanyUrl = "https://www.locumtenens.cc",
            Email = "support@locumtenens.example",
            TermsUrl = "https://www.locumtenens.cc/terms-of-use",
            AllowAuthorization = true,
            ApiVersion = "v1",
            AppVersion = AppVersionInfo.AssemblyInfoVersion,
            EnableAnnotationsForInheritance = true,
            EnableAnnotationsForPolymorphism = true,
        });
    }

    internal static class AppVersionInfo
    {
        public static string AssemblyInfoVersion =>
            GetAssemblyAttribute<AssemblyInformationalVersionAttribute>()
            .InformationalVersion?.Split('+').First() ?? "0";

        private static T GetAssemblyAttribute<T>() where T : Attribute =>
            typeof(AppVersionInfo).Assembly.GetCustomAttribute<T>().ThrowIfArgumentNull();
    }
}
