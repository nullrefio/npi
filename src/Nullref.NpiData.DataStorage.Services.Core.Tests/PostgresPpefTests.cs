using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The PPEF additions of the provider page and search (executive phase 1, G3) on PostgreSQL: the translation of the two <c>EXISTS</c> filters (with the
/// non-deterministic collation on the enrollment IDs) and the batched queries of the Medicare section must give the same answers as in memory. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresPpefTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site, public.fee_schedule_locality, public.fee_schedule_locality_county, public.fee_schedule_rate, public.provider_billing_organization, public.medicare_enrollment_specialty, public.medicare_enrollment_location, public.medicare_specialty_taxonomy CASCADE";

    [PostgresFact]
    public async Task Ppef_OnPostgres_FiltersAndFillsTheMedicareSection()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var providers = new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new AreaService(configuration), new FeeScheduleService(configuration), new FeatureSettings());

        var jane = (await providers.Get(MockNpis.SmithJane)).Medicare!;
        Assert.Equal(MockNpis.GeneralHospital, Assert.Single(jane.BillsThrough).OrganizationNpi);
        Assert.Equal(["14-08", "14-11"], jane.MedicareSpecialties.Select(x => x.ProviderTypeCode).ToList());
        Assert.Equal(["FL", "GA"], jane.EnrollmentLocations.Select(x => x.State).ToList());

        var byOrganization = await providers.Get(new ProviderListQueryModel { ReassignsToNpi = MockNpis.GeneralHospital });
        Assert.Equal(new[] { MockNpis.SmithJane, MockNpis.PatelAnilMd }.Order().ToList(), byOrganization.Items.Select(x => x.Npi).Order().ToList());

        var bySecondary = await providers.Get(new ProviderListQueryModel { MedicareSpecialtyFilter = ["14-11"] });
        Assert.Equal(new[] { MockNpis.SmithJane, MockNpis.PatelAnilMd }.Order().ToList(), bySecondary.Items.Select(x => x.Npi).Order().ToList());

        await context.Database.ExecuteSqlRawAsync(Truncate);
    }
}
