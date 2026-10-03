using System.Globalization;
using Microsoft.Extensions.Configuration;
using Serilog;
using Serilog.Extensions.Logging;

namespace Nullref.NpiData.Import;

/// <summary>
/// The importer's command line: <c>profile</c>, <c>import</c>, <c>import-taxonomy</c> (see <c>AGENTS.md</c>).
/// Options use the standard configuration syntax, <c>--Name=value</c>, and are case insensitive; the
/// connection string comes from <c>ConnectionStrings__Default</c>.
/// </summary>
public class Program
{
    public static async Task<int> Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = new CultureInfo("en-US");
        Log.Logger = new LoggerConfiguration().WriteTo.Console().CreateLogger();

        try
        {
            var configuration = new ConfigurationBuilder().StandardConfig(args).Build();
            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .CreateLogger();

            var command = configuration["Command"];
            // appsettings.json / appsettings.development.json supply the defaults; --File=<path> and
            // --TaxonomyFile=<path> (or File / TaxonomyFile environment variables) override them.
            var file = configuration["File"];
            var taxonomyFile = configuration["TaxonomyFile"];
            switch (command)
            {
                case "profile":
                    return Profile(file, configuration);
                case "import":
                    return await Import(file, configuration);
                case "import-taxonomy":
                    return await ImportTaxonomy(taxonomyFile, configuration);
                default:
                    Console.Error.WriteLine("""
                        Usage: Nullref.NpiData.Import <command> [--File=<path>] [options]
                          profile          read the file and print what an import would do (no database)
                          import           import an NPPES file
                                           --Limit=N --DryRun=true --BatchSize=50000
                                           --StartOffset=N --StartRow=N --MaxSeconds=N   (resume / time-boxed slices)
                          import-taxonomy  load the NUCC taxonomy CSV (--TaxonomyFile=<path>)
                        File / TaxonomyFile default to the values in appsettings.json / appsettings.development.json.
                        The connection string is ConnectionStrings__Default.
                        """);
                    return 2;
            }
        }
        catch (NppesFormatException ex)
        {
            Log.Fatal("{Message}", ex.Message);
            return 3;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Importer terminated unexpectedly");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    private static int Profile(string? file, IConfiguration configuration)
    {
        if (!FileExists(file))
        {
            return 2;
        }

        ProfileCommand.Run(file!, configuration.GetValue<long?>("Limit"), Console.Out);
        return 0;
    }

    private static async Task<int> Import(string? file, IConfiguration configuration)
    {
        if (!FileExists(file))
        {
            return 2;
        }

        var options = new ImportOptions
        {
            File = file!,
            Limit = configuration.GetValue<long?>("Limit"),
            DryRun = configuration.GetValue<bool>("DryRun"),
            StartOffset = configuration.GetValue<long>("StartOffset"),
            StartRow = configuration.GetValue<long>("StartRow"),
            MaxSeconds = configuration.GetValue<int?>("MaxSeconds"),
            BatchSize = configuration.GetValue<int?>("BatchSize") ?? 50_000,
        };

        var connectionString = configuration.GetConnectionString("Default");
        if (!options.DryRun && string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var importer = new NppesImporter(connectionString ?? string.Empty, loggerFactory, TimeProvider.System);
        var result = await importer.Run(options);

        foreach (var (column, count) in result.Truncations)
        {
            Log.Warning("{Count:N0} value(s) of {Column} were cut to fit the column", count, column);
        }

        Console.WriteLine($"ROWS={result.RowsRead} INSERTED={result.Inserted} UPDATED={result.Updated} UNCHANGED={result.Unchanged} REJECTED={result.Rejected}");
        Console.WriteLine(result.Finished ? "DONE" : $"NEXT_OFFSET={result.NextOffset} NEXT_ROW={result.NextRow}");
        return 0;
    }

    private static async Task<int> ImportTaxonomy(string? file, IConfiguration configuration)
    {
        if (!FileExists(file, "TaxonomyFile"))
        {
            return 2;
        }

        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var result = await new NuccTaxonomyImporter(connectionString, loggerFactory, TimeProvider.System).Run(file!);
        Console.WriteLine($"VERSION={result.Version} INSERTED={result.Inserted} UPDATED={result.Updated} UNCHANGED={result.Unchanged} REJECTED={result.Rejected}");
        return 0;
    }

    private static bool FileExists(string? file, string setting = "File")
    {
        if (!string.IsNullOrWhiteSpace(file) && File.Exists(file))
        {
            return true;
        }

        Console.Error.WriteLine($"File not found: '{file}'. Set \"{setting}\" in appsettings.development.json or pass --{setting}=<path>.");
        return false;
    }
}
