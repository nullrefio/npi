using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.ProviderChange.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The change feed on PostgreSQL (W3): the identity cursor, the case-insensitive state and NPI comparisons, and the migration's table.
/// Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresChangeFeedTests
{
    [PostgresFact]
    public async Task Feed_OnPostgres_CursorStateFilterWatchAndHistoryWork()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var runId = await context.ImportRun.Select(x => x.Id).FirstAsync();
        var jane = await context.Provider.Where(x => x.Npi == MockNpis.SmithJane).Select(x => x.Id).SingleAsync();
        var maria = await context.Provider.Where(x => x.Npi == MockNpis.JonesMaria).Select(x => x.Id).SingleAsync();
        DbEntity.ProviderChange Make(Guid provider, string npi, ProviderChangeTypeConstants type, string summary) => new()
        {
            ProviderId = provider, Npi = npi, ChangeType = type, ImportRunId = runId, DetectedTimestamp = DateTime.UtcNow, Summary = summary,
        };

        for (var i = 0; i < 3; i++)
        {
            context.ProviderChange.Add(Make(jane, MockNpis.SmithJane, ProviderChangeTypeConstants.NameChanged, $"jane {i}"));
            await context.SaveChangesAsync();
        }

        context.ProviderChange.Add(Make(maria, MockNpis.JonesMaria, ProviderChangeTypeConstants.ExclusionAdded, "maria"));
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new ProviderChangeService(configuration);

        var first = await service.Get(new ProviderChangeFeedQueryModel { Limit = 2 });
        var second = await service.Get(new ProviderChangeFeedQueryModel { Limit = 2, AfterSequence = first.NextAfterSequence });
        Assert.Equal(["jane 0", "jane 1"], first.Items.Select(x => x.Summary));
        Assert.Equal(["jane 2", "maria"], second.Items.Select(x => x.Summary));
        Assert.True(first.HasMore);
        Assert.False(second.HasMore);
        Assert.True(first.Items[0].Sequence < first.Items[1].Sequence);

        var tx = await service.Get(new ProviderChangeFeedQueryModel { StateFilter = ["tx"] });
        Assert.Equal(["maria"], tx.Items.Select(x => x.Summary));

        var watch = await service.Get(new ProviderChangeWatchQueryModel { Npis = [MockNpis.JonesMaria, MockNpis.LeeSam] });
        Assert.Equal(["maria"], watch.Items.Select(x => x.Summary));

        var history = await service.Get(MockNpis.SmithJane, new ProviderChangeHistoryQueryModel { PageSize = 2 });
        Assert.Equal(3, history.TotalItems);
        Assert.Equal(2, history.Items.Count);

        // The sequence is an identity ALWAYS column: writing one by hand must fail.
        await Assert.ThrowsAnyAsync<Exception>(() => context.Database.ExecuteSqlRawAsync(
            "INSERT INTO public.provider_change (id, sequence, provider_id, npi, change_type, import_run_id, detected_timestamp, summary, created_by, created_timestamp, modified_by, modified_timestamp) "
            + $"VALUES (gen_random_uuid(), 999, '{jane}', '{MockNpis.SmithJane}', 4, '{runId}', now(), 'x', 'x', now(), 'x', now())"));

        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
    }
}
