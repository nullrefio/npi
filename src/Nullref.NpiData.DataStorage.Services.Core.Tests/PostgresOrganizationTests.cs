using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Organization.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The organization queries (executive phase 1, G4) on PostgreSQL: the group-bys over the billing table, the correlated suppression filter and the leaderboard join
/// must translate and give the in-memory answers, with the non-deterministic collation on the text columns. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresOrganizationTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site, public.fee_schedule_locality, public.fee_schedule_locality_county, public.fee_schedule_rate, public.provider_billing_organization, public.medicare_enrollment_specialty, public.medicare_enrollment_location, public.medicare_specialty_taxonomy CASCADE";

    [PostgresFact]
    public async Task Organization_OnPostgres_CountsTheRosterAndRanksTheLeaderboard()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var taxonomy = new TaxonomyService(configuration);
        var providers = new ProviderService(configuration, taxonomy, new FakeZipGeolocation(), new AreaService(configuration), new FeeScheduleService(configuration), new FeatureSettings());
        var service = new OrganizationService(configuration, taxonomy, providers);

        var model = await service.Get(MockNpis.GeneralHospital);
        Assert.Equal(2, model.ClinicianCount);
        Assert.Equal(2, model.Specialties.Sum(x => x.Count));
        Assert.NotNull(model.Enrollment);

        var clinicians = await service.Get(MockNpis.GeneralHospital, new OrganizationCliniciansQueryModel { State = "ga", TaxonomyCode = "207q00000x" });
        Assert.Equal(MockNpis.SmithJane, Assert.Single(clinicians.Items).Npi);

        var ranked = await service.Get(new OrganizationLeaderboardQueryModel { Group = TaxonomyGroups.PrimaryCare, State = "GA", Search = "general" });
        var row = Assert.Single(ranked.Items);
        Assert.Equal(MockNpis.GeneralHospital, row.Npi);
        Assert.True(row.ClinicianCount >= 1);

        await context.Database.ExecuteSqlRawAsync(Truncate);
    }
}
