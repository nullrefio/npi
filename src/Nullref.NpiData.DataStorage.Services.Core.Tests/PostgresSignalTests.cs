using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.Area.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.FeeSchedule.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Provider.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Taxonomy.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The recruiter signal filters (executive release, V6) on PostgreSQL: each filter alone and combined, the switch off ignoring all of them, and the "recently moved"
/// filter waiting for 90 days of change history. Empties the provider tables, so it needs a scratch database.
/// </summary>
[Collection("Postgres")]
public class PostgresSignalTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site, public.fee_schedule_locality, public.fee_schedule_locality_county, public.fee_schedule_rate, public.provider_billing_organization, public.medicare_enrollment_specialty, public.medicare_enrollment_location, public.medicare_specialty_taxonomy, public.provider_signal, public.provider_change CASCADE";

    private static ProviderService Providers(DataContext context, bool signals)
    {
        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        return new ProviderService(configuration, new TaxonomyService(configuration), new FakeZipGeolocation(), new AreaService(configuration), new FeeScheduleService(configuration), new FeatureSettings { RecruiterSignals = signals });
    }

    private static async Task<List<string>> Npis(ProviderService providers, ProviderListQueryModel query)
        => (await providers.Get(query)).Items.Select(x => x.Npi).Order().ToList();

    [PostgresFact]
    public async Task Signals_OnPostgres_FilterAloneAndCombined_AndTheSwitchOffIgnoresThem()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        var jane = await context.Provider.Where(x => x.Npi == MockNpis.SmithJane).Select(x => x.Id).SingleAsync();
        var anil = await context.Provider.Where(x => x.Npi == MockNpis.PatelAnilMd).Select(x => x.Id).SingleAsync();
        var now = DateTime.UtcNow;
        context.ProviderSignal.Add(new DbEntity.ProviderSignal { ProviderId = jane, LicenseStateCount = 3, LatestOutOfStateLicenseIssueDate = now.AddDays(-20), LatestOutOfStateLicenseState = "WA", BillingOrganizationCount = 2, LargestGroupSize = 1, MedicareVolumePercentile = 95, ComputedTimestamp = now });
        context.ProviderSignal.Add(new DbEntity.ProviderSignal { ProviderId = anil, LicenseStateCount = 1, BillingOrganizationCount = 1, LargestGroupSize = 40, MedicareVolumePercentile = 60, ComputedTimestamp = now });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var on = Providers(context, signals: true);
        var off = Providers(context, signals: false);
        var everyone = await Npis(on, new ProviderListQueryModel());
        Assert.True(everyone.Count > 2);

        Assert.Equal([MockNpis.SmithJane], await Npis(on, new ProviderListQueryModel { MinLicenseStateCount = 2 }));
        Assert.Equal([MockNpis.SmithJane], await Npis(on, new ProviderListQueryModel { OutOfStateLicenseWithinDays = 30 }));
        Assert.Equal([MockNpis.SmithJane], await Npis(on, new ProviderListQueryModel { MinBillingOrganizationCount = 2 }));
        Assert.Equal([MockNpis.SmithJane], await Npis(on, new ProviderListQueryModel { MaxGroupSize = 1 }));
        Assert.Equal(new[] { MockNpis.SmithJane, MockNpis.PatelAnilMd }.Order().ToList(), await Npis(on, new ProviderListQueryModel { MaxGroupSize = 50 }));
        Assert.Equal([MockNpis.SmithJane], await Npis(on, new ProviderListQueryModel { MinMedicareVolumePercentile = 90 }));
        Assert.Equal(new[] { MockNpis.SmithJane, MockNpis.PatelAnilMd }.Order().ToList(), await Npis(on, new ProviderListQueryModel { MinMedicareVolumePercentile = 50 }));

        // combined: both must hold on the same signal row
        Assert.Equal([MockNpis.SmithJane], await Npis(on, new ProviderListQueryModel { MaxGroupSize = 50, MinMedicareVolumePercentile = 75 }));
        Assert.Empty(await Npis(on, new ProviderListQueryModel { MaxGroupSize = 1, MinBillingOrganizationCount = 2, MinLicenseStateCount = 4 }));

        // with the switch off every one of them is ignored
        Assert.Equal(everyone, await Npis(off, new ProviderListQueryModel { MinLicenseStateCount = 2, MaxGroupSize = 1, MinMedicareVolumePercentile = 90 }));

        // recently moved: ignored until the change feed reaches back 90 days
        var run = await context.ImportRun.Select(x => x.Id).FirstAsync();
        context.ProviderChange.Add(new DbEntity.ProviderChange { ProviderId = anil, Npi = MockNpis.PatelAnilMd, ChangeType = ProviderChangeTypeConstants.PracticeAddressChanged, ImportRunId = run, DetectedTimestamp = now.AddDays(-10), Summary = "Practice address changed" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        Assert.Equal(everyone, await Npis(on, new ProviderListQueryModel { PracticeAddressChangedWithinDays = 30 }));

        context.ProviderChange.Add(new DbEntity.ProviderChange { ProviderId = jane, Npi = MockNpis.SmithJane, ChangeType = ProviderChangeTypeConstants.TaxonomyChanged, ImportRunId = run, DetectedTimestamp = now.AddDays(-100), Summary = "Taxonomy changed" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();
        Assert.Equal([MockNpis.PatelAnilMd], await Npis(on, new ProviderListQueryModel { PracticeAddressChangedWithinDays = 30 }));
        Assert.Equal(everyone, await Npis(off, new ProviderListQueryModel { PracticeAddressChangedWithinDays = 30 }));

        // the provider page line: present only with the switch on, and only for a provider with a signal row
        var page = await on.Get(MockNpis.SmithJane);
        Assert.Equal(3, page.Signals!.LicenseStateCount);
        Assert.Equal("WA", page.Signals.LatestOutOfStateLicenseState);
        Assert.Equal(2, page.Signals.BillingOrganizationCount);
        Assert.NotNull(page.Signals.LatestOutOfStateLicenseIssueDate);
        Assert.Null((await on.Get(MockNpis.SmithJohn)).Signals);
        Assert.Null((await off.Get(MockNpis.SmithJane)).Signals);

        await context.Database.ExecuteSqlRawAsync(Truncate);
    }
}
