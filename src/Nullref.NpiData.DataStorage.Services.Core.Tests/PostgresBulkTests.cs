using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// Bulk verify and export on PostgreSQL (W4): a 5,000 row upload returns in under 30 seconds and an export stops at its cap. Set
/// <c>NPI_BULK_FILLER</c> to a row count (for example 1000000) to pad the provider table first, so the lookups run against an index of a realistic size.
/// Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresBulkTests(ITestOutputHelper output)
{
    [PostgresFact]
    public async Task VerifyBatch_FiveThousandRows_OnPostgres_ReturnsInUnderThirtySeconds_AndExportStopsAtTheCap()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var runId = await context.ImportRun.Select(x => x.Id).FirstAsync();
        var template = await context.Provider.AsNoTracking().FirstAsync(x => x.Npi == MockNpis.SmithJane);
        var npis = new List<string>();
        for (var i = 0; i < 5_000; i++)
        {
            var npi = NpiValidator.Complete($"2{i:00000000}");
            npis.Add(npi);
            context.Provider.Add(new DbEntity.Provider
            {
                Npi = npi, EntityType = template.EntityType, LastName = "ZZPERF", FirstName = "Row" + i, SourceHash = "x", LastImportRunId = runId,
                PracticeState = "GA", PracticeCity = "ATLANTA", PracticePostalCode5 = "30303",
            });
            if (i % 1000 == 999)
            {
                await context.SaveChangesAsync();
                context.ChangeTracker.Clear();
            }
        }

        if (int.TryParse(Environment.GetEnvironmentVariable("NPI_BULK_FILLER"), out var filler) && filler > 0)
        {
            var columns = await context.Database.SqlQueryRaw<string>("SELECT column_name AS \"Value\" FROM information_schema.columns WHERE table_schema = 'public' AND table_name = 'provider' ORDER BY ordinal_position").ToListAsync();
            var select = string.Join(", ", columns.Select(c => c switch { "id" => "gen_random_uuid()", "npi" => "'9' || lpad(g::text, 9, '0')", _ => "p." + c }));
            context.Database.SetCommandTimeout(TimeSpan.FromMinutes(15));
            var sw = Stopwatch.StartNew();
            await context.Database.ExecuteSqlRawAsync($"INSERT INTO public.provider ({string.Join(", ", columns)}) SELECT {select} FROM public.provider p, generate_series(1, {filler}) g WHERE p.npi = '{MockNpis.SmithJane}'");
            await context.Database.ExecuteSqlRawAsync("ANALYZE public.provider");
            output.WriteLine($"filler of {filler:N0} rows: {sw.Elapsed.TotalSeconds:N1} s");
        }

        context.Database.SetCommandTimeout(TimeSpan.FromSeconds(60));
        context.ChangeTracker.Clear();
        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var providers = new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new AreaService(configuration), new FeeScheduleService(configuration), new FeatureSettings());
        var features = FeatureSettings.From(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["Features:BulkVerify"] = "true" }).Build());
        var service = new ProviderBulkService(configuration, providers, features);

        var rows = npis.Select(n => new ProviderVerifyBatchRowModel { Npi = n, LastName = "zzperf", LicenseState = "TX", LicenseNumber = "50505" }).ToList();
        var timer = Stopwatch.StartNew();
        var verified = await service.Verify(new ProviderVerifyBatchModel { Rows = rows });
        timer.Stop();
        output.WriteLine($"verify-batch of {rows.Count:N0} rows: {timer.Elapsed.TotalSeconds:N1} s, {verified.Content.Length / 1024:N0} KiB");

        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(30), $"took {timer.Elapsed}");
        Assert.Equal(5_000, verified.RowCount);
        var text = System.Text.Encoding.UTF8.GetString(verified.Content);
        Assert.Equal(5_001, text.Split("\r\n", StringSplitOptions.RemoveEmptyEntries).Length);
        Assert.DoesNotContain("NotFound", text);

        timer.Restart();
        var small = await service.Export(new ProviderListQueryModel { LastName = "ZZPERF" });
        output.WriteLine($"export of {small.RowCount:N0} rows: {timer.Elapsed.TotalSeconds:N1} s");
        Assert.Equal(5_000, small.RowCount);
        Assert.False(small.Truncated);

        if (filler > ProviderBulkService.ExportMaxRows)
        {
            timer.Restart();
            var capped = await service.Export(new ProviderListQueryModel { StateFilter = ["GA"] });
            output.WriteLine($"export capped at {capped.RowCount:N0} of {capped.TotalMatches:N0}: {timer.Elapsed.TotalSeconds:N1} s");
            Assert.Equal(ProviderBulkService.ExportMaxRows, capped.RowCount);
            Assert.True(capped.Truncated);
        }

        if (Environment.GetEnvironmentVariable("NPI_BULK_KEEP") != "1")
        {
            await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
        }
    }
}
