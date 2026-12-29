using Nullref.Common.DependencyInjection;
using Nullref.LocumTenens.DataStorage.Services.Core;
using static Nullref.LocumTenens.WebsiteApi.ValidatorTests.Assemblies;

namespace Nullref.LocumTenens.WebsiteApi.ValidatorTests;

/// <summary>standards.md §8, §13 and §14, enforced.</summary>
public class ServiceConventionTests
{
    [Fact]
    public void Verify_Services_Have_ScopedLifetime()
        => AssertNone(ServiceTypes.Where(t => t.GetCustomAttribute<ScopedLifetimeAttribute>() is null).Select(t => t.Name),
            "Services without [ScopedLifetime]");

    [Fact]
    public void ValidateNoExtraDependencyInjectionParams()
    {
        var provided = typeof(IServiceConfiguration).GetProperties().Select(p => p.PropertyType).ToHashSet();
        AssertNone(ServiceTypes.SelectMany(t => t.GetConstructors().SelectMany(c => c.GetParameters().Skip(1)
                .Where(p => provided.Contains(p.ParameterType))
                .Select(p => $"{t.Name}({p.ParameterType.Name})"))),
            "Services injecting something IServiceConfiguration already provides");
    }

    [Fact]
    public void ServiceConfiguration_IsTheFirstConstructorArgument()
        => AssertNone(ServiceTypes.Where(t => t.GetConstructors().Any(c => c.GetParameters().FirstOrDefault()?.ParameterType != typeof(IServiceConfiguration)))
                .Select(t => t.Name),
            "Services whose first constructor argument is not IServiceConfiguration");

    /// <summary>No <c>Async</c> suffix, and the method never repeats the type it is on:
    /// <c>JobService.GetJob</c> is <c>JobService.Get</c>.</summary>
    [Fact]
    public void Validate_ServicesNotVerboseNames()
    {
        var interfaces = Services.GetTypes().Where(t => t.IsInterface && t.Name.EndsWith("Service"));
        AssertNone(interfaces.SelectMany(i =>
            {
                var noun = i.Name[1..^"Service".Length];
                return i.GetMethods()
                    .Where(m => m.Name.EndsWith("Async") || m.Name.Contains(noun, StringComparison.Ordinal))
                    .Select(m => $"{i.Name}.{m.Name}");
            }),
            "Service methods with an Async suffix or repeating their own type name");
    }

    [Fact]
    public void Installers_HaveOnlyAParameterlessConstructor()
        => AssertNone(Api.GetTypes().Concat(Services.GetTypes())
                .Where(t => t.IsClass && !t.IsAbstract && typeof(IServiceInstaller).IsAssignableFrom(t)
                    && t.GetConstructors().Any(c => c.GetParameters().Length > 0))
                .Select(t => t.Name),
            "Service installers with constructor parameters");

    [Fact]
    public void UserContextModel_IsNotAttributeRegistered()
        => Assert.Null(typeof(UserContextModel).GetCustomAttribute<LifetimeAttribute>());
}
