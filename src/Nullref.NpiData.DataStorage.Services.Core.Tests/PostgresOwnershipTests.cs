using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The ownership explorer queries (executive phase 1, G5) on PostgreSQL: the per-enrollment flag group-by, the owner group-by with its flag filter and the ZIP join of the map
/// layer must translate and give the in-memory answers under the non-deterministic collation. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresOwnershipTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site, public.fee_schedule_locality, public.fee_schedule_locality_county, public.fee_schedule_rate, public.provider_billing_organization, public.medicare_enrollment_specialty, public.medicare_enrollment_location, public.medicare_specialty_taxonomy CASCADE";

    [PostgresFact]
    public async Task Ownership_OnPostgres_SummarizesListsAndMaps()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new OwnershipService(configuration);

        var summary = await service.Get(new OwnershipSummaryQueryModel { State = "ga" });
        Assert.Equal(2, summary.FacilityCount);
        var pe = summary.Flags.Single(x => x.Flag == OwnershipFlagConstants.PrivateEquity && x.FacilityType == FacilityTypeConstants.Hospital);
        Assert.Equal((1, 0, 0), (pe.Yes, pe.No, pe.NotPublished));

        var owners = await service.Get(new OwnerListQueryModel { Search = "FIXTURE", Flag = OwnershipFlagConstants.ForProfit, State = "ga" });
        Assert.Equal([MockEnrichment.SharedOwnerPacId, MockEnrichment.PrivateEquityOwnerPacId], owners.Items.Select(x => x.OwnerPacId).ToList());

        var owner = await service.Get(MockEnrichment.SharedOwnerPacId);
        Assert.Equal(2, owner.Facilities.Count);

        var points = (await new MapPointService(configuration).Get(new OwnershipMapPointQueryModel { Flag = OwnershipFlagConstants.PrivateEquity })).Items;
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(points).Ccn);

        await context.Database.ExecuteSqlRawAsync(Truncate);
    }
}
