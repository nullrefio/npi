using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MedicalEquipmentSupplier.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The equipment supplier search (W5) on PostgreSQL: the case-insensitive collation of the text columns, the category filter and the category counts must
/// work as in memory. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresSupplierTests
{
    [PostgresFact]
    public async Task Suppliers_OnPostgres_MatchCaseInsensitivelyAndCountCategories()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new MedicalEquipmentSupplierService(configuration);

        Assert.Equal(["34300001", "34300002"], (await service.Get(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = ["canes AND/OR crutches"] })).Items.Select(x => x.SupplierId).Order().ToList());
        Assert.Equal(["34300001"], (await service.Get(new MedicalEquipmentSupplierListQueryModel { Search = "PEACH", StateFilter = ["ga"], Zip5Filter = "30303" })).Items.Select(x => x.SupplierId).ToList());
        Assert.Equal(["34300001"], (await service.Get(new MedicalEquipmentSupplierListQueryModel { CategoryFilter = ["Canes and/or Crutches", "OXYGEN equipment and/or supplies"] })).Items.Select(x => x.SupplierId).ToList());
        Assert.Equal([2, 1, 2], (await service.GetCategories()).Items.Select(x => x.SupplierCount).ToList());
        Assert.Equal(["Canes and/or Crutches", "Oxygen Equipment and/or Supplies"], (await service.Get("34300001")).Categories);

        await context.Database.ExecuteSqlRawAsync("TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site CASCADE");
    }
}
