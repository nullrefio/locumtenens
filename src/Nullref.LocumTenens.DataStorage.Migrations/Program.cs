using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Nullref.EFCore.Extensions;
using Nullref.LocumTenens.Infrastructure.ConfigurationProviders;
using Serilog;

namespace Nullref.LocumTenens.DataStorage.Migrations;

/// <summary>
/// The migration runner. Applies every pending migration to the configured database and exits —
/// this is what the deploy pipeline runs before starting the API, and what a developer runs after
/// pulling a new migration. The API itself never migrates (standards.md §6).
/// </summary>
/// <remarks>
/// Order, each step idempotent: <c>Database.Migrate()</c>, then the hand-written SQL that EF cannot
/// scaffold (<see cref="CalcDistanceFunction"/>). Configuration follows <c>StandardConfig</c>, so
/// <c>ConnectionStrings__Default</c> from the deploy compose file wins over any local file.
/// </remarks>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

        try
        {
            var configuration = new ConfigurationBuilder().StandardConfig(args).Build();

            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .CreateLogger();

            var connectionString = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Log.Fatal(
                    "No ConnectionStrings:Default value found. Set it in appsettings.development.json " +
                    "or as the ConnectionStrings__Default environment variable.");
                return 1;
            }

            var options = new DbContextOptionsBuilder<DataMigrationContext>()
                .UseLocumTenensNpgsql(connectionString)
                .Options;

            using (var context = new DataMigrationContext(new ContextStartup(null), options))
            {
                Log.Information("Applying migrations (history table {HistoryTable})...", DataMigrationContext.HistoryTable);
                await context.Database.MigrateAsync();
                Log.Information("Migrations applied");
            }

            // public.calc_distance is hand-written SQL that "dotnet ef migrations add" has no way to
            // scaffold, so it is created here rather than inside a migration — where the next
            // regeneration would drop it. It is idempotent, so running it on every deploy costs
            // nothing and means the function can never drift from the model that maps it.
            await CalcDistanceFunction.EnsureAsync(connectionString);
            Log.Information("Database functions ensured");
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Migration runner failed");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
