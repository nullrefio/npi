using System.Globalization;
using Microsoft.Extensions.Configuration;
using Serilog;

namespace Nullref.NpiData.DataStorage.Migrations;

/// <summary>
/// The migration runner: applies every pending EF migration, then the embedded <c>Scripts/Always/*.sql</c>
/// the model cannot express (<see cref="SqlScripts"/>). Deploys run it before the API starts; the API itself
/// never migrates and never seeds.
/// </summary>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

        try
        {
            // appsettings.json, appsettings.development.json (Debug only), command line, then
            // environment variables, so a ConnectionStrings__Default set by a deploy always wins.
            var configuration = new ConfigurationBuilder().StandardConfig(args).Build();

            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .CreateLogger();

            var connectionString = configuration.GetConnectionString("Default");
            if (string.IsNullOrWhiteSpace(connectionString))
            {
                Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default, or add it to appsettings.development.json for a Debug run.");
                return 1;
            }

            if (configuration.GetValue<bool>("Recreate"))
            {
                await DatabaseRecreator.Recreate(connectionString, configuration.GetValue<bool>("AllowRemote"));
            }

            var options = new DbContextOptionsBuilder<DataContext>()
                .UseNpiDataNpgsql(connectionString)
                .Options;

            using (var context = new DataContext(new ContextStartup(null), options))
            {
                Log.Information("Applying migrations");
                await context.Database.MigrateAsync();
                Log.Information("Migrations applied");
            }

            await SqlScripts.RunAlways(connectionString);
            Log.Information("Scripts are up to date");
            return 0;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Migration runner terminated unexpectedly");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }
}
