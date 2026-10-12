using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The area queries (W7) on PostgreSQL: the substring and join translation of the state rate, the non-deterministic collation on the county and group
/// columns, and the provider area context must give the same answers as in memory. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresAreaTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE";

    [PostgresFact]
    public async Task Area_OnPostgres_ReturnsTheCountyTheStateRateAndTheProviderContext()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new AreaService(configuration);

        var fulton = await service.Get("13121");
        Assert.Equal(1_066_710, fulton.Demographics!.Population);
        Assert.Equal("12060", fulton.Cbsa!.CbsaCode);
        Assert.Equal(["29-1123", "29-1171", "29-1215"], fulton.Wages.Select(x => x.SocCode).ToList());
        var primary = fulton.Supply.Single(x => x.TaxonomyGroup == TaxonomyGroups.PrimaryCare);
        Assert.NotNull(primary.Per100k);
        Assert.Equal(primary.Per100k, primary.StatePer100k);

        // the field is matched without case on the way in and compared exactly after it is canonicalised
        var supply = (await service.GetCountySupply("primary care")).Items;
        Assert.Contains(supply, x => x.CountyFips == "13121");

        var contexts = await service.GetProviderContexts([new ProviderAreaInput("30342", "207Q00000X"), new ProviderAreaInput("30342", "207q00000x"), new ProviderAreaInput("99999", "207Q00000X"), new ProviderAreaInput(null, null)]);
        Assert.Equal("13121", contexts[0]!.CountyFips);
        Assert.Equal(TaxonomyGroups.PrimaryCare, contexts[0]!.SupplyGroup);
        Assert.Equal(TaxonomyGroups.PrimaryCare, contexts[1]!.SupplyGroup);
        Assert.Null(contexts[2]);
        Assert.Null(contexts[3]);

        await context.Database.ExecuteSqlRawAsync(Truncate);
    }
}
