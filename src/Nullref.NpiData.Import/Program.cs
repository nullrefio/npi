using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Nullref.EFCore.Extensions;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.Import.Sources;
using Nullref.NpiData.Infrastructure.Geolocation;
using Nullref.NpiData.Infrastructure.Ops;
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

        IConfiguration? configuration = null;
        string? command = null;
        try
        {
            configuration = ImportDb.WithCommandTimeout(new ConfigurationBuilder().StandardConfig(args).Build());
            Log.Logger = new LoggerConfiguration()
                .ReadFrom.Configuration(configuration)
                .Enrich.FromLogContext()
                .CreateLogger();

            // The first argument without a dash is the command (`update`, `import --File=...`) and wins over the "Command"
            // setting, so a "Command" left in appsettings.development.json does not hijack it; --Command=x also works.
            command = args.FirstOrDefault(x => !x.StartsWith('-') && !x.StartsWith('/')) ?? configuration["Command"];
            var code = await Dispatch(command, configuration);
            if (code != 0)
            {
                await AlertFailure(configuration, command, $"exit code {code}");
            }

            return code;
        }
        catch (NppesFormatException ex)
        {
            Log.Fatal("{Message}", ex.Message);
            await AlertFailure(configuration, command, ex.Message);
            return 3;
        }
        catch (SourceFormatException ex)
        {
            Log.Fatal("{Message}", ex.Message);
            await AlertFailure(configuration, command, ex.Message);
            return 3;
        }
        catch (NppesPageException ex)
        {
            Log.Fatal("{Message}", ex.Message);
            await AlertFailure(configuration, command, ex.Message);
            return 3;
        }
        catch (UpdateGapException ex)
        {
            Log.Fatal("{Message}", ex.Message);
            await AlertFailure(configuration, command, ex.Message);
            return 4;
        }
        catch (Exception ex)
        {
            Log.Fatal(ex, "Importer terminated unexpectedly");
            await AlertFailure(configuration, command, $"{ex.GetType().Name} (see the import log)");
            return 1;
        }
        finally
        {
            await Log.CloseAndFlushAsync();
        }
    }

    /// <summary>The commands that load data. A failure of one of these raises an alert; a bad command line (exit code 2) or a read-only command does not.</summary>
    private static readonly string[] AlertingCommands = ["import", "import-taxonomy", "update", "refresh-all"];

    private static async Task AlertFailure(IConfiguration? configuration, string? command, string reason)
    {
        if (configuration is null || command is null || !AlertingCommands.Contains(command) || reason == "exit code 2")
        {
            return;
        }

        // The reason never holds provider data: an exit code, a layout message from a header check, or an exception type.
        await CreateNotifier(configuration).NotifyAsync(new OpsAlert(OpsAlertKind.ImportFailed, $"Importer command '{command}' failed", reason));
    }

    internal static IOpsNotifier CreateNotifier(IConfiguration configuration) =>
        OpsNotifier.Create(configuration, new SerilogLoggerFactory(Log.Logger).CreateLogger("Ops"));

    private static async Task<int> Dispatch(string? command, IConfiguration configuration)
    {
        // appsettings.json / appsettings.development.json supply the defaults; --File=<path> and
        // --TaxonomyFile=<path> (or File / TaxonomyFile environment variables) override them.
        var file = configuration["File"];
        var taxonomyFile = configuration["TaxonomyFile"];
        switch (command)
        {
            case "profile":
                return Profile(file, configuration);
            case "import" when IsGeolocation(configuration):
                return await ImportGeolocation(configuration);
            case "import":
                return await Import(file, configuration);
            case "import-taxonomy":
                return await ImportTaxonomy(taxonomyFile, configuration);
            case "update":
                return await Update(configuration);
            case "refresh-all":
                return await RefreshAll(configuration);
            case "check-health":
                return await CheckHealth(configuration);
            case "suppress":
                return await Suppress(configuration);
            case "recompute-supply":
                return await RecomputeSupply(configuration);
            case "recompute-landing":
                return await RecomputeLanding(configuration);
            case "recompute-billing-orgs":
                return await RecomputeBillingOrganizations(configuration);
            case "recompute-market":
                return await RecomputeMarket(configuration);
            case "recompute-signals":
                return await RecomputeSignals(configuration);
            case "fetch-acs":
                return await FetchAcs(configuration);
            case "fetch-va":
                return await FetchVa(configuration);
            case "import-fee-schedule":
                return await ImportFeeSchedule(configuration);
            case "sources":
                foreach (var known in SourceRegistry.All)
                {
                    Console.WriteLine($"{known.Name,-26} {(int)known.Kind,3}  {(known is ISnapshotImportSource ? "snapshot replace" : "NPPES merge")}");
                }

                Console.WriteLine($"{nameof(ImportFileKindConstants.NullrefGeolocation),-26} {(int)ImportFileKindConstants.NullrefGeolocation,3}  cache fill (no file; --RefreshAll=true --Limit=N --DryRun=true)");
                return 0;
            default:
                Console.Error.WriteLine("""
                    Usage: Nullref.NpiData.Import <command> [--File=<path>] [options]
                      profile          read the file and print what an import would do (no database)
                                       --Source=<name> picks the file format; the default is NppesFull
                      import           import a file: an NPPES file by default, any other source with --Source=<name>
                                       --Limit=N --DryRun=true --BatchSize=50000
                                       --StartOffset=N --StartRow=N --MaxSeconds=N   (NPPES: resume / time-boxed slices)
                                       --Skip=N   (NPPES: read past the first N records without loading them; by record count, no byte offset needed)
                                       --AsOf=yyyy-MM-dd --DataYear=yyyy --SourceUrl=<url>   (other sources: recorded on the run)
                                       --AcceptMassChange=true   (let a snapshot, an NPPES file or a deactivation report that changes very many rows through)
                                       NullrefGeolocation needs no file: it resolves new practice ZIPs (--RefreshAll=true, --Limit=N, --DryRun=true)
                      refresh-all      import every enrichment file found in a drop folder that was not loaded yet (same kind, name and size
                                       = loaded), in dependency order, then nothing else: run `update` (NPPES) first, then this
                                       --Directory=<folder> --DryRun=true (print the plan) --DataYear=yyyy (for yearly files with no _yyyy in the name)
                                       --SkipGeolocation=true (the ZIP location fill otherwise runs first when Geolocation:BaseUrl is set)
                                       --Only=<Source[,Source]> (just these sources, e.g. --Only=StateBoardDe; skips the ZIP location fill)
                                       --Force=true (reload a file even when the same name and size already loaded)
                                       a file is named after its source: OigLeie.csv, CmsPartDByProvider_2023.csv; exit code 6 when a source failed
                      sources          list the source names
                      check-health     print each source's freshness and each disk's free space; alert when a source just went stale or a disk is low
                                       (exit code 7 when something needs attention; run it once a day: check-health.bat)
                      suppress         hide a provider's street address from display for a documented safety reason (plan W-D9); operator only
                                       --Npi=<npi> --Practice=true --Mailing=true --Reason="<why, kept internally>" --ReviewedBy="<who approved>"
                                       --Remove=true deletes the suppression. The provider stays findable; name, licenses and exclusions stay shown
                      import-fee-schedule  load one year of the CMS Medicare Physician Fee Schedule (plan W6) from the rvuNNx.zip download or the folder it was
                                       unpacked to: --File=<zip or folder> --DataYear=yyyy [--DryRun=true]. Replaces that year; the previous year is kept
                      recompute-supply recompute the active providers per county and field (area_provider_supply) from the data already loaded;
                      recompute-landing recompute the landing page tables (landing_city, landing_specialty_area) and the registrations per month (registration_month) from the data already loaded;
                      recompute-billing-orgs recompute the organizations each clinician bills Medicare through (provider_billing_organization) from the PPEF reassignments already loaded;
                      recompute-signals recompute the dated recruiter facts per provider (provider_signal) from the data already loaded;
                      recompute-market recompute the supply per county and field with age bands and new registrations (market_supply) from the data already loaded;
                                       it also runs after every NPPES import and after a Census ACS or ZIP-to-county load
                      fetch-acs        download the ACS 5-year data profile for every county and ZCTA from the Census API into acs_<year>.csv
                                       --DataYear=yyyy --Directory=<folder> (needs Census:ApiKey / Census__ApiKey); then `import --Source=CensusAcs --DataYear=yyyy`
                      fetch-va         download the VA health facilities from the VA Lighthouse Facilities API into VaFacilities.csv
                                       --Directory=<folder> (needs Va:ApiKey / Va__ApiKey); then `import --Source=VaFacilities --File=VaFacilities.csv`
                      import-taxonomy  load the NUCC taxonomy CSV (--TaxonomyFile=<path>)
                      update           download the weekly incremental files and the monthly deactivation report from the
                                       CMS page and apply what is new (run it every week; nothing new means nothing happens)
                                       --DryRun=true --AllowFull=true --Since=yyyyMMdd --SkipDeactivation=true
                                       --ForceDeactivation=true --KeepFiles=true --WorkDirectory=<path> --PageUrl=<url>
                    File / TaxonomyFile default to the values in appsettings.json / appsettings.development.json.
                    The connection string is ConnectionStrings__Default.
                    """);
                return 2;
        }
    }

    private static bool IsGeolocation(IConfiguration configuration) =>
        string.Equals(configuration["Source"], nameof(ImportFileKindConstants.NullrefGeolocation), StringComparison.OrdinalIgnoreCase);

    /// <summary><c>import --Source=NullrefGeolocation</c>: fills the ZIP coordinate cache from the geolocation gateway (no file).</summary>
    private static async Task<int> ImportGeolocation(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        var dryRun = configuration.GetValue<bool>("DryRun");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var services = new ServiceCollection();
        services.AddSingleton<ILoggerFactory>(loggerFactory);
        services.AddLogging();
        services.AddZipGeolocation(configuration);
        await using var provider = services.BuildServiceProvider();
        await using var scope = provider.CreateAsyncScope();
        var settings = provider.GetRequiredService<GeolocationSettings>();
        if (!dryRun && string.IsNullOrWhiteSpace(settings.BaseUrl))
        {
            Log.Fatal("Geolocation:BaseUrl is not configured (the gateway's address). Set Geolocation__BaseUrl.");
            return 2;
        }

        var options = new ZipGeoOptions
        {
            RefreshAll = configuration.GetValue<bool>("RefreshAll"),
            Limit = configuration.GetValue<int?>("Limit"),
            BatchSize = configuration.GetValue<int?>("BatchSize") ?? 500,
            DryRun = dryRun,
        };
        var result = await new ZipGeoImporter(connectionString, loggerFactory, TimeProvider.System, scope.ServiceProvider.GetRequiredService<IZipGeolocationService>()).Run(options);
        Console.WriteLine($"SOURCE={nameof(ImportFileKindConstants.NullrefGeolocation)} CANDIDATES={result.Candidates} INSERTED={result.Inserted} UPDATED={result.Updated} NOTFOUND={result.NotFound} UNAVAILABLE={result.Unavailable}");
        return result.Unavailable > 0 ? 5 : 0;
    }

    /// <summary>Resolves <c>--Source=</c> (default NppesFull). Null, with a message, when the name is unknown.</summary>
    private static IImportSource? ResolveSource(IConfiguration configuration)
    {
        var name = configuration["Source"];
        if (string.IsNullOrWhiteSpace(name))
        {
            return NppesSource.Full;
        }

        var source = SourceRegistry.Find(name);
        if (source is null)
        {
            Console.Error.WriteLine($"Unknown source '{name}'. Known sources: {string.Join(", ", SourceRegistry.All.Select(x => x.Name))}.");
        }

        return source;
    }

    private static int Profile(string? file, IConfiguration configuration)
    {
        if (ResolveSource(configuration) is not { } source || !FileExists(file))
        {
            return 2;
        }

        if (source is ISnapshotImportSource snapshot)
        {
            SourceProfiler.Run(snapshot, file!, configuration.GetValue<long?>("Limit"), Console.Out);
            return 0;
        }

        ProfileCommand.Run(file!, configuration.GetValue<long?>("Limit"), Console.Out);
        return 0;
    }

    private static async Task<int> Import(string? file, IConfiguration configuration)
    {
        if (ResolveSource(configuration) is not { } source || !FileExists(file))
        {
            return 2;
        }

        if (source is ISnapshotImportSource snapshot)
        {
            return await ImportSnapshot(snapshot, file!, configuration);
        }

        var options = new ImportOptions
        {
            File = file!,
            Limit = configuration.GetValue<long?>("Limit"),
            DryRun = configuration.GetValue<bool>("DryRun"),
            StartOffset = configuration.GetValue<long>("StartOffset"),
            StartRow = configuration.GetValue<long>("StartRow"),
            Skip = configuration.GetValue<long>("Skip"),
            MaxSeconds = configuration.GetValue<int?>("MaxSeconds"),
            BatchSize = configuration.GetValue<int?>("BatchSize") ?? 10_000,
            SkipUnchangedBeforeSending = configuration.GetValue<bool?>("SkipUnchanged") ?? true,
            FileKind = source.Kind,
            AcceptMassChange = configuration.GetValue<bool>("AcceptMassChange"),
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

    private static async Task<int> ImportSnapshot(ISnapshotImportSource source, string file, IConfiguration configuration)
    {
        DateTime? asOf = null;
        if (configuration["AsOf"] is { Length: > 0 } asOfText)
        {
            if (!DateTime.TryParseExact(asOfText, ["yyyy-MM-dd", "yyyyMMdd"], CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var parsed))
            {
                Log.Fatal("--AsOf must be yyyy-MM-dd or yyyyMMdd, got '{AsOf}'.", asOfText);
                return 2;
            }

            asOf = parsed;
        }

        var options = new SnapshotImportOptions
        {
            File = file,
            Limit = configuration.GetValue<long?>("Limit"),
            DryRun = configuration.GetValue<bool>("DryRun"),
            BatchSize = configuration.GetValue<int?>("BatchSize") ?? 100_000,
            SourceAsOfDate = asOf,
            SourceDataYear = configuration.GetValue<int?>("DataYear"),
            SourceUrl = configuration["SourceUrl"] is { Length: > 0 } url ? url : null,
            AcceptMassChange = configuration.GetValue<bool>("AcceptMassChange"),
        };

        var connectionString = configuration.GetConnectionString("Default");
        if (!options.DryRun && string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var result = await new SnapshotImporter(connectionString ?? string.Empty, loggerFactory, TimeProvider.System).Run(source, options);

        foreach (var (column, count) in result.Truncations)
        {
            Log.Warning("{Count:N0} value(s) of {Column} were cut to fit the column", count, column);
        }

        foreach (var (name, count) in result.Counters)
        {
            Log.Information("{Name}: {Count:N0}", name, count);
        }

        Console.WriteLine($"SOURCE={source.Name} ROWS={result.RowsRead} INSERTED={result.Inserted} UNMATCHED={result.Unmatched} REJECTED={result.Rejected}");
        Console.WriteLine(result.Finished ? "DONE" : "STOPPED_EARLY");
        if (result.Finished && !options.DryRun)
        {
            await OpsChecks.CheckUnmatchedSpike(connectionString!, source.Kind, CreateNotifier(configuration), loggerFactory.CreateLogger("Ops"));
        }

        return 0;
    }

    /// <summary><c>suppress</c>: sets or removes a provider's display suppression (see <see cref="SuppressCommand"/>).</summary>
    private static async Task<int> Suppress(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        var options = new SuppressOptions
        {
            Npi = configuration["Npi"] ?? string.Empty,
            Practice = configuration.GetValue<bool>("Practice"),
            Mailing = configuration.GetValue<bool>("Mailing"),
            Reason = configuration["Reason"],
            ReviewedBy = configuration["ReviewedBy"],
            Remove = configuration.GetValue<bool>("Remove"),
        };
        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var contextOptions = new DbContextOptionsBuilder<DataContext>().UseNpiDataNpgsql(connectionString, loggerFactory).Options;
        await using var context = new DataContext(new ContextStartup(NppesImporter.AuditUser), contextOptions);
        return await SuppressCommand.Run(context, options, DateTime.UtcNow, Console.Out, Console.Error);
    }

    /// <summary><c>recompute-supply</c>: rebuilds <c>area_provider_supply</c> from the loaded NPPES, ZIP-to-county and ACS data.</summary>
    private static async Task<int> RecomputeSupply(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var rows = await AreaSupply.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Console.WriteLine($"SUPPLY_ROWS={rows}");
        return 0;
    }

    /// <summary><c>recompute-landing</c>: rebuilds <c>landing_city</c> and <c>landing_specialty_area</c> (plan W9) from the loaded NPPES and ZIP-to-county data.</summary>
    private static async Task<int> RecomputeLanding(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var (cities, rows) = await LandingPlaces.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        var registrationRows = await RegistrationMonths.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Console.WriteLine($"LANDING_CITIES={cities} LANDING_ROWS={rows} REGISTRATION_ROWS={registrationRows}");
        return 0;
    }

    /// <summary><c>recompute-billing-orgs</c>: rebuilds <c>provider_billing_organization</c> from the loaded PPEF reassignments and Medicare enrollments.</summary>
    private static async Task<int> RecomputeBillingOrganizations(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var result = await BillingOrganizations.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Console.WriteLine($"BILLING_ORG_ROWS={result.Rows} REASSIGNMENTS={result.Reassignments} UNRESOLVED_INDIVIDUAL={result.UnresolvedIndividual} UNRESOLVED_RECEIVING={result.UnresolvedReceiving} GIVING_IS_ORGANIZATION={result.GivingIsOrganization} RECEIVING_IS_INDIVIDUAL={result.ReceivingIsIndividual} SAME_PAIR={result.SamePair}");
        return 0;
    }

    /// <summary><c>recompute-signals</c>: rebuilds <c>provider_signal</c> from the loaded licenses, billing organizations, groups and utilization.</summary>
    private static async Task<int> RecomputeSignals(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var rows = await ProviderSignals.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Console.WriteLine($"SIGNAL_ROWS={rows}");
        return 0;
    }

    /// <summary><c>recompute-market</c>: rebuilds <c>market_supply</c> from the loaded NPPES, Doctors and Clinicians, ZIP-to-county and billing organization data.</summary>
    private static async Task<int> RecomputeMarket(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        await using var connection = new Npgsql.NpgsqlConnection(connectionString);
        await connection.OpenAsync();
        var rows = await MarketSupplyCompute.Recompute(connection, null, DateTime.UtcNow, CancellationToken.None);
        Console.WriteLine($"MARKET_ROWS={rows}");
        return 0;
    }

    /// <summary><c>import-fee-schedule</c>: loads one year of the CMS Physician Fee Schedule (see <see cref="FeeSchedule.FeeScheduleImporter"/>).</summary>
    private static async Task<int> ImportFeeSchedule(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        var path = configuration["File"]; // not "Path": that would read the PATH environment variable
        var year = configuration.GetValue<int?>("DataYear");
        var dryRun = configuration.GetValue<bool>("DryRun");
        if (string.IsNullOrWhiteSpace(path) || year is null || (!dryRun && string.IsNullOrWhiteSpace(connectionString)))
        {
            Console.Error.WriteLine("import-fee-schedule needs --File=<folder or rvuNNx.zip> --DataYear=yyyy (and ConnectionStrings__Default unless --DryRun=true).");
            return 2;
        }

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var importer = new FeeSchedule.FeeScheduleImporter(connectionString ?? string.Empty, loggerFactory, TimeProvider.System);
        try
        {
            var result = await importer.Run(new FeeSchedule.FeeScheduleOptions { Path = path, Year = year.Value, DryRun = dryRun, SourceUrl = configuration["SourceUrl"] }, CancellationToken.None);
            Console.WriteLine($"LOCALITIES={result.Localities} COUNTIES={result.Counties} RATES={result.Rates} UNRESOLVED={result.UnresolvedCounties} CONFLICTS={result.CountyConflicts} SKIPPED={result.SkippedRows} WRITTEN={result.Written}");
            return 0;
        }
        catch (FeeSchedule.FeeScheduleFormatException ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 3;
        }
    }

    /// <summary><c>fetch-va</c>: writes <c>VaFacilities.csv</c> from the VA Lighthouse Facilities API (see <see cref="VaFetcher"/>).</summary>
    private static async Task<int> FetchVa(IConfiguration configuration)
    {
        var apiKey = configuration["Va:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            Console.Error.WriteLine("fetch-va needs a VA Lighthouse API key (Va__ApiKey; a free key from developer.va.gov).");
            return 2;
        }

        var directory = configuration["Directory"] ?? ".";
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, "VaFacilities.csv");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var rows = await VaFetcher.Run(http, apiKey, file, Console.Out, CancellationToken.None);
        Console.WriteLine($"FILE={file} ROWS={rows}");
        return 0;
    }

    /// <summary><c>fetch-acs</c>: writes <c>acs_&lt;year&gt;.csv</c> from the Census API (see <see cref="AcsFetcher"/>).</summary>
    private static async Task<int> FetchAcs(IConfiguration configuration)
    {
        var year = configuration.GetValue<int?>("DataYear");
        var apiKey = configuration["Census:ApiKey"];
        if (year is null || string.IsNullOrWhiteSpace(apiKey))
        {
            Console.Error.WriteLine("fetch-acs needs --DataYear=yyyy and a Census API key (Census__ApiKey; a free key from api.census.gov/data/key_signup.html).");
            return 2;
        }

        var directory = configuration["Directory"] ?? ".";
        Directory.CreateDirectory(directory);
        var file = Path.Combine(directory, $"acs_{year}.csv");
        using var http = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
        var rows = await AcsFetcher.Run(http, year.Value, apiKey, file, Console.Out, CancellationToken.None);
        Console.WriteLine($"FILE={file} ROWS={rows}");
        return 0;
    }

    /// <summary><c>check-health</c>: source freshness and disk space, with alerts (see <see cref="OpsChecks"/>).</summary>
    private static async Task<int> CheckHealth(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        return await OpsChecks.CheckHealth(configuration, connectionString, CreateNotifier(configuration), DateTime.UtcNow, Console.Out);
    }

    private static async Task<int> Update(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        var defaults = new UpdateOptions();
        DateOnly? since = null;
        if (configuration["Since"] is { Length: > 0 } sinceText)
        {
            if (!DateOnly.TryParseExact(sinceText, ["yyyyMMdd", "yyyy-MM-dd"], CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
            {
                Log.Fatal("--Since must be yyyyMMdd or yyyy-MM-dd, got '{Since}'.", sinceText);
                return 2;
            }

            since = parsed;
        }

        var options = new UpdateOptions
        {
            PageUrl = configuration["PageUrl"] is { Length: > 0 } page ? page : defaults.PageUrl,
            WorkDirectory = configuration["WorkDirectory"] is { Length: > 0 } work ? work : defaults.WorkDirectory,
            DryRun = configuration.GetValue<bool>("DryRun"),
            AllowFull = configuration.GetValue<bool>("AllowFull"),
            Since = since,
            SkipDeactivation = configuration.GetValue<bool>("SkipDeactivation"),
            ForceDeactivation = configuration.GetValue<bool>("ForceDeactivation"),
            KeepFiles = configuration.GetValue<bool>("KeepFiles"),
            BatchSize = configuration.GetValue<int?>("BatchSize") ?? defaults.BatchSize,
            AcceptMassChange = configuration.GetValue<bool>("AcceptMassChange"),
        };

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Nullref.NpiData.Import/1.0 (NPPES updater)");

        var result = await new NppesUpdater(connectionString, loggerFactory, TimeProvider.System, http).Run(options);

        Console.WriteLine($"DATA_THROUGH_BEFORE={result.AppliedThroughBefore:yyyy-MM-dd} DATA_THROUGH_AFTER={result.AppliedThroughAfter:yyyy-MM-dd}");
        Console.WriteLine($"FULL={result.FullImported} WEEKLY_FILES={result.WeeklyApplied.Count} DEACTIVATION={result.DeactivationApplied}{(options.DryRun ? " DRYRUN" : string.Empty)}");
        Console.WriteLine(result.NothingToDo ? "UP_TO_DATE" : "DONE");
        if (result.SideFileFailures.Count > 0)
        {
            Console.WriteLine($"SIDE_FILES_FAILED={string.Join(',', result.SideFileFailures)}");
            return 1;
        }

        return 0;
    }

    /// <summary><c>refresh-all</c>: the scheduled job (see Import/AGENTS.md "Scheduling").</summary>
    private static async Task<int> RefreshAll(IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("Default");
        var directory = configuration["Directory"];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            Log.Fatal("ConnectionStrings:Default is not configured. Set ConnectionStrings__Default.");
            return 2;
        }

        if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
        {
            Console.Error.WriteLine($"--Directory must be an existing folder (got '{directory}').");
            return 2;
        }

        using var loggerFactory = new SerilogLoggerFactory(Log.Logger);
        var runner = new RefreshAllRunner(connectionString, loggerFactory, CreateNotifier(configuration));
        IReadOnlySet<string>? only = null;
        if (configuration["Only"] is { Length: > 0 } onlyList)
        {
            var names = onlyList.Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            var unknown = names.Where(n => !RefreshPlanner.Order.Contains(n, StringComparer.OrdinalIgnoreCase)).ToList();
            if (unknown.Count > 0)
            {
                Console.Error.WriteLine($"--Only names no drop-folder source: {string.Join(", ", unknown)}. Choose from: {string.Join(", ", RefreshPlanner.Order)}.");
                return 2;
            }

            only = RefreshPlanner.Order.Where(o => names.Contains(o, StringComparer.OrdinalIgnoreCase)).ToHashSet(StringComparer.Ordinal);
        }

        var force = configuration.GetValue<bool>("Force");
        var plan = await runner.Plan(directory, configuration.GetValue<int?>("DataYear"), only, force);
        foreach (var step in plan)
        {
            Console.WriteLine($"{(step.Import ? "IMPORT" : "SKIP  ")} {step.Source,-26} {step.File ?? "-",-40} {(step.DataYear is { } y ? $"year {y}  " : string.Empty)}{step.Reason}");
        }

        if (configuration.GetValue<bool>("DryRun"))
        {
            return 0;
        }

        var geolocationBaseUrl = configuration["Geolocation:BaseUrl"];
        if (only is null && !configuration.GetValue<bool>("SkipGeolocation") && !string.IsNullOrWhiteSpace(geolocationBaseUrl))
        {
            var code = await ImportGeolocation(configuration);
            Console.WriteLine($"GEOLOCATION EXIT={code}");
        }

        var failed = await runner.Run(directory, plan);
        Console.WriteLine($"REFRESH_ALL IMPORTED={plan.Count(x => x.Import) - failed} FAILED={failed}");
        return failed > 0 ? 6 : 0;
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
