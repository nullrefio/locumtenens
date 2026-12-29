using System.Reflection;
using System.Text;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using NodaTime;
using NodaTime.Serialization.SystemTextJson;
using Nullref.Common.Caching;
using Nullref.Common.DependencyInjection;
using Nullref.Docuparse.Parsing;
using Nullref.EFCore.Extensions;
using Nullref.LocumTenens.DataStorage.Services.Core;
using Nullref.LocumTenens.DataStorage.Services.Core.Features.StaticData.Services;
using Nullref.LocumTenens.Infrastructure;
using Nullref.LocumTenens.Integrations.Hirehub.Services;
using Nullref.LocumTenens.WebsiteApi.Controllers;
using Nullref.LocumTenens.WebsiteApi.Exceptions;
using Nullref.LocumTenens.WebsiteApi.Middleware;
using Serilog;

[assembly: ApiConventionType(typeof(DefaultApiResponses))]

namespace Nullref.LocumTenens.WebsiteApi;

public sealed class Startup
{
    private readonly IWebHostEnvironment _environment;

    public Startup(IConfiguration configuration, IWebHostEnvironment environment)
    {
        Configuration = configuration;
        _environment = environment;
    }

    private IConfiguration Configuration { get; }

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddControllers()
            .AddJsonOptions(x =>
            {
                // Enums go on the wire as names ("Interviewing", "Week"), not integers. The
                // numeric values are contractual in the database; the JSON contract is the name,
                // which is what makes an API response readable and a client's switch statement
                // safe against a renumbering that will never happen anyway.
                x.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
                x.JsonSerializerOptions.ConfigureForNodaTime(DateTimeZoneProviders.Tzdb);
            });

        services.AddCors(options =>
        {
            options.AddDefaultPolicy(policy =>
                policy.AllowAnyOrigin().AllowAnyHeader().AllowAnyMethod());
        });

        // PostgreSQL when a connection string is configured, otherwise an empty in-memory database
        // so the API boots without one. Startup neither migrates nor seeds: schema comes from the
        // migration runner, and a real database gets its dataset from the MockData.TestHarness
        // console app.
        services.AddScoped<IContextStartup>(_ => new ContextStartup(null));
        var connectionString = Configuration.GetConnectionString("Default");
        services.AddDbContext<DataContext>((sp, options) =>
        {
            if (!string.IsNullOrWhiteSpace(connectionString))
                options.UseLocumTenensNpgsql(connectionString);
            else
                options.UseInMemoryDatabase("locumtenens");
        });

        services.AddScoped<ICacheProvider, MemoryCacheProvider>();

        // The one clock every service reads through IServiceConfiguration.DateService.
        services.AddSingleton<IDateService, DateService>();

        // One caller context per request, reachable under both of its shapes. Registering the
        // concrete type once and forwarding the interface to it is what guarantees the instance
        // UserContextMiddleware writes UserId on is the instance every service in that request
        // reads it back from — two separate AddScoped registrations would hand out two separate
        // objects and the id would silently always be empty.
        services.AddScoped<UserContextModel>();
        services.AddScoped<IUserContextService>(sp => sp.GetRequiredService<UserContextModel>());

        // Local JWT auth: tokens are minted by TokenService using this same signing key, issuer and
        // audience, never obtained from a third-party provider.
        var jwtSettings = Configuration.GetSection("Jwt").Get<JwtSettings>() ?? new JwtSettings();
        if (string.IsNullOrWhiteSpace(jwtSettings.SigningKey))
        {
            throw new InvalidOperationException(
                "Jwt:SigningKey is not configured. The API refuses to start rather than sign tokens " +
                "with an empty key — see Nullref.LocumTenens.Infrastructure.JwtSettings.");
        }
        if (string.IsNullOrWhiteSpace(jwtSettings.Audience))
        {
            // ValidateAudience is on below, and an empty Audience makes the JWT library omit the
            // aud claim entirely — login succeeds and every authenticated call after it 401s in
            // under a millisecond. Failing at startup is far cheaper to diagnose.
            throw new InvalidOperationException(
                "Jwt:Audience is not configured. With ValidateAudience on, an empty audience 401s " +
                "every authenticated request immediately after a successful login.");
        }
        services.AddSingleton(jwtSettings);

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = jwtSettings.Issuer,
                    ValidateAudience = true,
                    ValidAudience = jwtSettings.Audience,
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtSettings.SigningKey)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromMinutes(1),
                };
            });
        services.AddAuthorization();

        // Registers IResumeDocumentParser, which ClinicianDocumentService takes. Without it the
        // service still compiles and the API still boots — it fails on the first resume upload,
        // which is exactly the class of miss ServiceInstallerTests exists to turn into a red build.
        services.AddDocuparse();

        services.AddHttpClient();

        // Points GeoLocationLookupService (Services.Core) at the GeoLocation ApiGateway
        // (C:\code\Nullref.GeoLocation), which geocodes every job write and backs the search
        // page's mile-radius facet. Unlike JwtSettings above there is no guard here: an
        // unreachable geocoder degrades the city filter to a substring match, which is a worse
        // search rather than an insecure one — see GeoLocationSettings for that argument in full.
        services.AddSingleton(Configuration.GetSection("GeoLocation").Get<GeoLocationSettings>() ?? new GeoLocationSettings());
        // Points NpiDataGateway (Services.Core) at the open NpiData API. Server-side only; see NpiDataSettings.
        services.AddSingleton(Configuration.GetSection("NpiData").Get<NpiDataSettings>() ?? new NpiDataSettings());

        // Rate Benchmarks: the posting minimum behind every snapshot cell, and the daily job that
        // writes the snapshots. There is no scheduler in this solution, so the job is a hosted
        // service (like HirehubSyncWorker) rather than a Hangfire task.
        services.AddSingleton(Configuration.GetSection("RateBenchmarks").Get<RateBenchmarkSettings>() ?? new RateBenchmarkSettings());
        services.AddHostedService<HostedServices.RateSnapshotWorker>();
        services.AddHostedService<HostedServices.NpiRegistryWorker>();

        //
        // HirehubSyncService brings in the HireHub integration assembly: its services, its installer
        // (settings, the generated client, the secret protector) and the background sync worker.
        // The integration stays off until a site admin saves a token on Admin > HireHub.
        services.InstallServicesAllAssemblies(Configuration, Assembly.GetExecutingAssembly()
            .ToAssemblies()
            .Include<StaticDataService>()
            .Include<HirehubSyncService>());
    }

    public void Configure(WebApplication app)
    {
        app.UseSerilogRequestLogging();

        // UseDeveloperExceptionPage must be registered before ConfigureExceptionHandler:
        // middleware registered later runs closer to the endpoint, so registering the developer
        // page after our handler would let it swallow ForbiddenException and friends into a
        // generic 500 before ExceptionHandlerMiddleware ever sees them.
        if (_environment.IsDevelopment())
        {
            app.UseSwagger(c =>
            {
                c.RouteTemplate = "api/swagger/{documentName}/swagger.json";
            });

            app.UseSwaggerUI(c =>
            {
                c.RoutePrefix = "api/swagger";
                c.SwaggerEndpoint("v1/swagger.json", "LocumTenens API");
            });

            app.UseDeveloperExceptionPage();
        }
        else
        {
            app.UseHsts();
        }

        app.ConfigureExceptionHandler();

        app.UseCors();

        app.UseRateLimiter();

        app.UseAuthentication();

        // After UseAuthentication, or HttpContext.User carries no claims yet and every request
        // would reach the service layer looking anonymous; before UseAuthorization, so the caller
        // is already on IUserContextService when any policy or endpoint runs (standards.md §7).
        app.UseUserContext();

        app.UseAuthorization();

        app.MapControllers();
    }
}
