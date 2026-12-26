using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.DataStorage;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// Display suppression (W2) on PostgreSQL: the migration's table, the unique 1:1 key, and the NPI-list query behind
/// <c>ApplySuppressions</c> must work as in memory. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresSuppressionTests
{
    [PostgresFact]
    public async Task Suppression_OnPostgres_HidesTheStreetOnEveryPathAndKeepsTheProviderFindable()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var janeId = await context.Provider.Where(x => x.Npi == MockNpis.SmithJane).Select(x => x.Id).SingleAsync();
        context.ProviderDisplaySuppression.Add(new DbEntity.ProviderDisplaySuppression
        {
            ProviderId = janeId, SuppressPracticeAddress = true, SuppressMailingAddress = false, Reason = "test", RequestedDate = DateTime.UtcNow, ReviewedBy = "tester",
        });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        // one row per provider: a second suppression for the same provider is rejected by the unique index
        context.ProviderDisplaySuppression.Add(new DbEntity.ProviderDisplaySuppression
        {
            ProviderId = janeId, SuppressPracticeAddress = false, SuppressMailingAddress = true, Reason = "dup", RequestedDate = DateTime.UtcNow, ReviewedBy = "tester",
        });
        await Assert.ThrowsAnyAsync<Exception>(() => context.SaveChangesAsync());
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new AreaService(configuration), new FeeScheduleService(configuration), new FeatureSettings());

        var one = await service.Get(MockNpis.SmithJane);
        var many = await service.Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithJane, MockNpis.SmithJohn] });
        var list = await service.Get(new ProviderListQueryModel { PostalCode = "30342" });

        Assert.True(one.AddressSuppressed);
        Assert.Null(one.PracticeAddressLine1);
        Assert.Equal("30342", one.PracticePostalCode);
        Assert.True(many.Items.Single(x => x.Npi == MockNpis.SmithJane).AddressSuppressed);
        Assert.False(many.Items.Single(x => x.Npi == MockNpis.SmithJohn).AddressSuppressed);
        Assert.NotNull(many.Items.Single(x => x.Npi == MockNpis.SmithJohn).PracticeAddressLine1);
        Assert.True(list.Items.Single(x => x.Npi == MockNpis.SmithJane).AddressSuppressed);

        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
    }
}
