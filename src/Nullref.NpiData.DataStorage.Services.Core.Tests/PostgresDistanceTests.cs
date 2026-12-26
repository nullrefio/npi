using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Microsoft.Extensions.Logging;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>A fact that needs a real PostgreSQL database; skipped unless <c>NPI_TEST_CONNECTION</c> names a migrated scratch database.</summary>
public sealed class PostgresFactAttribute : FactAttribute
{
    public PostgresFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(ConnectionString))
        {
            Skip = "Set NPI_TEST_CONNECTION to a migrated scratch PostgreSQL database to run this test.";
        }
    }

    public static string? ConnectionString => Environment.GetEnvironmentVariable("NPI_TEST_CONNECTION");
}

/// <summary>
/// The distance search's SQL (E6.2) on PostgreSQL: the correlated haversine order key must translate and give the same order as in memory.
/// It EMPTIES the provider tables, so it needs a scratch database; the importer's tests do the same.
/// </summary>
[Collection("Postgres")]
public class PostgresDistanceTests(ITestOutputHelper output)
{
    [PostgresFact]
    public async Task Near_OnPostgres_OrdersByDistanceThenLastNameThenNpi_AndPagesConsistently()
    {
        var sql = new List<string>();
        using var loggerFactory = LoggerFactory.Create(b => b.AddProvider(new SqlCapture(sql)).SetMinimumLevel(LogLevel.Information));
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, loggerFactory);
        builder.UseLoggerFactory(loggerFactory);
        var options = builder.Options;
        await using var context = new DataContext(new ContextStartup("test-user"), options);

        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new AreaService(configuration), new FeeScheduleService(configuration), new FeatureSettings());

        var all = await service.Get(new ProviderListQueryModel { NearPostalCode = "30303", RadiusMiles = 25, Status = ProviderStatusFilterConstants.All, PageSize = 100 });
        var one = await service.Get(new ProviderListQueryModel { NearPostalCode = "30303", RadiusMiles = 25, Status = ProviderStatusFilterConstants.All, PageSize = 2, PageNumber = 1 });
        var two = await service.Get(new ProviderListQueryModel { NearPostalCode = "30303", RadiusMiles = 25, Status = ProviderStatusFilterConstants.All, PageSize = 2, PageNumber = 2 });
        var desc = await service.Get(new ProviderListQueryModel { NearPostalCode = "30303", RadiusMiles = 25, Order = "DistanceMiles,Desc", Status = ProviderStatusFilterConstants.All, PageSize = 100 });

        foreach (var statement in sql.Where(x => x.Contains("sin(", StringComparison.OrdinalIgnoreCase)).Take(1))
        {
            output.WriteLine(statement);
        }

        foreach (var (name, page) in new[] { ("all", all), ("one", one), ("two", two), ("desc", desc) })
        {
            output.WriteLine($"{name}: " + string.Join(" | ", page.Items.Select(x => $"{x.Npi} {x.LastName ?? x.OrganizationName} {x.PracticePostalCode} {x.DistanceMiles}")));
        }

        Assert.Contains(sql, x => x.Contains("asin(", StringComparison.OrdinalIgnoreCase) && x.Contains("ORDER BY", StringComparison.OrdinalIgnoreCase));
        Assert.True(all.Items.Count >= 4);
        Assert.Equal(all.Items.Select(x => x.DistanceMiles).OrderBy(x => x).ToList(), all.Items.Select(x => x.DistanceMiles).ToList());
        Assert.Equal(all.Items.Take(4).Select(x => x.Npi).ToList(), one.Items.Concat(two.Items).Select(x => x.Npi).ToList());
        Assert.Equal(all.Items.Select(x => x.DistanceMiles).ToList(), desc.Items.Select(x => x.DistanceMiles).Reverse().ToList());

        // within one ZIP the order is last name (PostgreSQL puts a missing one, an organization, last), then NPI
        foreach (var group in all.Items.GroupBy(x => x.PracticePostalCode![..5]))
        {
            var expected = group.OrderBy(x => x.LastName is null).ThenBy(x => x.LastName, StringComparer.OrdinalIgnoreCase).ThenBy(x => x.Npi, StringComparer.Ordinal).Select(x => x.Npi).ToList();
            Assert.Equal(expected, group.Select(x => x.Npi).ToList());
        }

        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
    }

    private sealed class SqlCapture(List<string> sink) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoryName) => new Logger(sink);

        public void Dispose()
        {
        }

        private sealed class Logger(List<string> sink) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                var text = formatter(state, exception);
                if (text.Contains("SELECT", StringComparison.Ordinal))
                {
                    sink.Add(text);
                }
            }
        }
    }
}
