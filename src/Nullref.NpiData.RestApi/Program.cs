using System.Globalization;
using Nullref.NpiData.Infrastructure;
using Serilog;

namespace Nullref.NpiData.RestApi;

public class Program
{
    public static void Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");

        // Bootstrap logger: active during startup until the configured logger is built.
        Log.Logger = new LoggerConfiguration()
            .WriteTo.Console()
            .CreateBootstrapLogger();

        try
        {
            var builder = WebApplication.CreateBuilder(args);

            // appsettings.json, appsettings.development.json (Debug builds only), command line,
            // then environment variables (ConnectionStrings__Default, Jwt__SigningKey, ...).
            builder.Configuration.StandardConfig(builder.Environment.ContentRootPath, args);

            // Replace the default logging with Serilog, configured from appsettings. The static
            // logger is preserved so several hosts in one test process do not race on it.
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
            Log.Fatal(ex, "Host terminated unexpectedly");
        }
        finally
        {
            Log.CloseAndFlush();
        }
    }
}
