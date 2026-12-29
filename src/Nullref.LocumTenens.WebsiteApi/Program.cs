using System.Globalization;
using Serilog;

namespace Nullref.LocumTenens.WebsiteApi;

public class Program
{
    public static void Main(string[] args)
    {
        // Bootstrap logger: active during startup until the configured logger is built.
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .CreateBootstrapLogger();

        try
        {
            // Money, dates and number formatting never depend on the host's locale (standards.md §18).
            CultureInfo.DefaultThreadCurrentCulture = CultureInfo.GetCultureInfo("en-US");
            CultureInfo.DefaultThreadCurrentUICulture = CultureInfo.GetCultureInfo("en-US");

            var builder = WebApplication.CreateBuilder(args);

            // Configuration is WebApplication's own default chain (appsettings.json →
            // appsettings.{Environment}.json → environment variables → command line), not
            // StandardConfig: StandardConfig clears the sources, which would also discard the
            // settings WebApplicationFactory injects for the integration tests. The console
            // runnables (migrations, TestHarness) do use StandardConfig. Deliberate — see AGENTS.md.

            builder.Host.UseSerilog((context, services, configuration) => configuration
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext(), preserveStaticLogger: true);

            var startup = new Startup(builder.Configuration, builder.Environment);
            startup.ConfigureServices(builder.Services);

            var app = builder.Build();
            startup.Configure(app);
            app.Run();
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Application terminated unexpectedly");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
