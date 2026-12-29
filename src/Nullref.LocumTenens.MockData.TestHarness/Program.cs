using Microsoft.Extensions.Configuration;
using Nullref.EFCore.Extensions;
using Nullref.LocumTenens.Infrastructure.ConfigurationProviders;
using Serilog;

namespace Nullref.LocumTenens.MockData.TestHarness;

/// <summary>
/// Runs <see cref="MockDataSeeder"/> against a real PostgreSQL database.
/// </summary>
/// <remarks>
/// <para>
/// <b>This is destructive.</b> With <c>MockData:PurgeData</c> true — the default — it deletes
/// every facility, clinician, job, application, saved job, saved search and message in the target
/// database before rebuilding them. Check which database <c>ConnectionStrings:Default</c> points
/// at before running it.
/// </para>
/// <para>
/// It always targets PostgreSQL: there is no in-memory fallback, because a seeder that silently
/// filled a throwaway database instead of the one you meant would be worse than useless. No
/// connection string means exit code 1.
/// </para>
/// <para>
/// Configuration is <c>StandardConfig</c>: <c>appsettings.json</c>, then
/// <c>appsettings.development.json</c> in Debug builds, then the command line, then environment
/// variables — so a deploy can point this at a different database without editing anything.
/// </para>
/// </remarks>
public class Program
{
    public static int Main(string[] args)
    {
        var configuration = new ConfigurationBuilder().StandardConfig(args).Build();

        Log.Logger = new LoggerConfiguration()
            .ReadFrom.Configuration(configuration)
            .Enrich.FromLogContext()
            .CreateLogger();

        try
        {
            var connectionString = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Log.Fatal(
                    "No ConnectionStrings:Default value found. Set it in appsettings.json, in " +
                    "appsettings.development.json, or as the ConnectionStrings__Default environment variable.");
                return 1;
            }

            var purgeData = configuration.GetValue("MockData:PurgeData", true);
            var jobsPerWeightUnit = configuration.GetValue("MockData:JobsPerWeightUnit", MockDataSeeder.DefaultJobsPerWeightUnit);

            var options = new DbContextOptionsBuilder<DataContext>()
                .UseLocumTenensNpgsql(connectionString)
                .Options;

            using var context = new DataContext(new ContextStartup(null), options);
            using var loggerFactory = LoggerFactory.Create(builder => builder.AddSerilog());
            var logger = loggerFactory.CreateLogger<Program>();

            Log.Information(
                "Seeding PostgreSQL (purgeData: {PurgeData}, jobsPerWeightUnit: {JobsPerWeightUnit})...",
                purgeData, jobsPerWeightUnit);

            var started = DateTime.UtcNow;
            MockDataSeeder.Seed(context, purgeData, jobsPerWeightUnit, logger);
            var elapsed = DateTime.UtcNow - started;

            Log.Information(
                "Seed complete in {Seconds:F1}s — {Jobs} jobs, {Facilities} facilities, {Clinicians} clinicians, {Applications} applications.",
                elapsed.TotalSeconds,
                context.Job.Count(),
                context.Facility.Count(),
                context.Clinician.Count(),
                context.JobApplication.Count());

            Log.Information("Demo logins: clinician1@test.com … clinician{N}@test.com and facility1@test.com … (password: test)", MockDataSeeder.ClinicianCount);

            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Seeding failed");
            return 1;
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
