using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Nullref.LocumTenens.DataStorage;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.Location.Services;
using Nullref.LocumTenens.DataStorage.Services.Core.Tests;
using Nullref.LocumTenens.MockData;

namespace Nullref.LocumTenens.WebsiteApi.Tests;

/// <summary>
/// Boots the real <see cref="Startup"/>/<see cref="Program"/> pipeline — routing, auth, the
/// exception handler, model validation, the lot — against an isolated in-memory
/// <see cref="DataContext"/>, unique per factory instance. One factory per test class via
/// <c>IClassFixture</c>, so classes cannot see each other's writes.
/// </summary>
/// <remarks>
/// <para>
/// <b>Why boot the whole pipeline.</b> The service tests already prove the service layer. What is
/// left to prove is everything between the socket and the service: that <c>[Authorize]</c> is on
/// the actions that need it, that <c>UserContextMiddleware</c> actually lands the token's subject
/// on <c>IUserContextService</c>, that a domain exception becomes the right status code, and that
/// the JSON on the wire is the shape the website parses. None of that is reachable by calling a
/// service directly.
/// </para>
/// <para>
/// <b>Configuration.</b> <see cref="Startup"/> deliberately throws when <c>Jwt:SigningKey</c> or
/// <c>Jwt:Audience</c> is unset rather than signing tokens with an empty key, and the shipped
/// <c>appsettings.json</c> leaves the key empty on purpose. The factory therefore supplies a
/// test-only key. It also forces an empty connection string — an empty string rather than null,
/// because a null in-memory value falls through to a lower-priority provider, and a developer's
/// <c>appsettings.Development.json</c> may point at a real database.
/// </para>
/// </remarks>
public class CustomWebApplicationFactory : WebApplicationFactory<Program>
{
    /// <summary>
    /// Test-only signing key. Never a deployed one, and long enough for HMAC-SHA256's 256-bit
    /// minimum — a shorter key throws inside the JWT handler rather than failing a test cleanly.
    /// </summary>
    public const string TestSigningKey = "locumtenens-integration-test-signing-key-not-a-secret-0123456789";

    public const string TestIssuer = "locumtenens-tests";
    public const string TestAudience = "locumtenens-tests";

    /// <summary>
    /// The demo password every seeded account shares. See <c>MockDataSeeder</c>.
    /// </summary>
    public const string SeededPassword = "test";

    private readonly string _databaseName = Guid.NewGuid().ToString();

    protected override IHost CreateHost(IHostBuilder builder)
    {
        var host = base.CreateHost(builder);

        using (var scope = host.Services.CreateScope())
        {
            // Startup neither migrates nor seeds — schema comes from the migration runner and a
            // real database gets its dataset from the MockData.TestHarness console app — so this
            // is what puts anything in front of the endpoints under test. jobsPerWeightUnit: 1
            // keeps the catalog at roughly 830 jobs, which builds in a couple of seconds.
            var context = scope.ServiceProvider.GetRequiredService<DataContext>();
            MockDataSeeder.Seed(context, purgeData: false, jobsPerWeightUnit: 1, smallTest: true);
        }

        return host;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Swagger is only wired up in Development, and SwaggerSpecTests reads it.
        builder.UseEnvironment("Development");

        builder.ConfigureAppConfiguration((_, config) =>
        {
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:Default"] = "",
                ["Jwt:Issuer"] = TestIssuer,
                ["Jwt:Audience"] = TestAudience,
                ["Jwt:SigningKey"] = TestSigningKey,
                ["Jwt:ExpirationDays"] = "1",
                // The rate limiter would otherwise start rejecting midway through a class that
                // makes a few dozen calls, and the failure looks like a broken endpoint.
                ["RateLimiting:PermitLimit"] = "100000",
                ["RateLimiting:PayBenchmarkPermitLimit"] = "100000",
                // A background snapshot job would write to the in-memory database under a running test.
                ["RateBenchmarks:SnapshotWorkerEnabled"] = "false",
            });
        });

        builder.ConfigureTestServices(services =>
        {
            // Startup's AddDbContext registers an IDbContextOptionsConfiguration<DataContext>
            // lambda. Removing only DbContextOptions<DataContext> leaves that lambda in place, so
            // both shapes go, and the in-memory provider below is then the only one.
            services.RemoveAll<IDbContextOptionsConfiguration<DataContext>>();
            services.RemoveAll<DbContextOptions<DataContext>>();
            services.AddDbContext<DataContext>(options => options.UseInMemoryDatabase(_databaseName));

            // The real ILocationLookupService calls out to the GeoLocation ApiGateway over HTTP,
            // which nothing in this test suite hosts. Swap in the same fake the service-layer
            // tests use so these tests never depend on network access or an external service.
            services.RemoveAll<ILocationLookupService>();
            services.AddSingleton<ILocationLookupService, FakeLocationLookupService>();
        });
    }
}
