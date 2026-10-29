using Nullref.NpiData.DataStorage;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The staffing demand queries (executive release, V5.2) on PostgreSQL: the correlated name and state lookups, the share expression, the outlier
/// split, the latest-quarter filter and the owner flag join must translate and give the in-memory answers under the non-deterministic collation. Empties the provider tables.
/// </summary>
[Collection("Postgres")]
public class PostgresStaffingDemandTests
{
    private const string Truncate = "TRUNCATE public.provider, public.import_run, public.taxonomy, public.facility, public.facility_enrollment, public.facility_owner, public.medical_equipment_supplier, public.zip_geo, public.zip_county, public.county_cbsa, public.area_demographics, public.occupation_wage, public.area_provider_supply, public.facility340b_entity, public.va_facility, public.health_center_site, public.fee_schedule_locality, public.fee_schedule_locality_county, public.fee_schedule_rate, public.provider_billing_organization, public.medicare_enrollment_specialty, public.medicare_enrollment_location, public.medicare_specialty_taxonomy, public.hospital_cost_report, public.nursing_home_staffing, public.nursing_home_profile CASCADE";

    private static DateTime D(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    [PostgresFact]
    public async Task Staffing_OnPostgres_RanksSplitsOutliersAndSummarizes()
    {
        var builder = new DbContextOptionsBuilder<DataContext>();
        builder.UseNpiDataNpgsql(PostgresFactAttribute.ConnectionString!, NullLoggerFactory.Instance);
        await using var context = new DataContext(new ContextStartup("test-user"), builder.Options);
        await context.Database.ExecuteSqlRawAsync(Truncate);
        MockDataSeeder.Seed(context);
        context.ChangeTracker.Clear();

        void Report(string ccn, long salaries, long contract, DateTime end, long record) => context.HospitalCostReport.Add(new DbEntity.HospitalCostReport
        {
            Ccn = ccn, ReportRecordNumber = record, FileYear = 2024, FiscalYearBegin = end.AddYears(-1).AddDays(1), FiscalYearEnd = end, ProviderTypeCode = 1, TypeOfControlCode = 2,
            TotalSalaries = salaries, ContractLaborDirectPatientCare = contract,
        });
        Report(MockEnrichment.PeachtreeGeneralCcn, 75_000_000, 25_000_000, D(2024, 6, 30), 2);
        Report(MockEnrichment.DecaturLtacCcn, 90_000_000, 10_000_000, D(2024, 6, 30), 3);
        Report(MockEnrichment.HoustonRehabCcn, 57_000_000, 43_000_000, D(2024, 6, 30), 4);
        const string home = "115100";
        context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment
        {
            EnrollmentId = "O2020115100", FacilityType = FacilityTypeConstants.SkilledNursing, ProviderType = "PART A PROVIDER - SKILLED NURSING FACILITY", Ccn = home, Npi = "1111511099",
            PacId = "5011510099", OrganizationName = "FIXTURE NURSING CENTER LLC", OrganizationStructure = "LLC", EnrollmentState = "GA",
        });
        context.FacilityOwner.Add(new DbEntity.FacilityOwner
        {
            EnrollmentId = "O2020115100", FacilityType = FacilityTypeConstants.SkilledNursing, OwnerPacId = "0100000099", OwnerType = OwnerTypeConstants.Organization, OwnerName = "FIXTURE CAPITAL",
            RoleCode = "34", Role = "5% OR GREATER DIRECT OWNERSHIP INTEREST", IsPrivateEquity = true,
        });
        context.NursingHomeProfile.Add(new DbEntity.NursingHomeProfile { Ccn = home, ChainId = 419, ChainName = "FIXTURE CARE GROUP", StaffingRating = 3, TotalNursingTurnover = 44.9m });
        foreach (var (quarter, contract) in new[] { ("2026Q1", 10m), ("2026Q2", 40m) })
        {
            context.NursingHomeStaffing.Add(new DbEntity.NursingHomeStaffing { Ccn = home, Quarter = quarter, DaysReported = 91, MeanCensus = 60m, RnEmployeeHours = 60m, RnContractHours = contract });
        }

        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var configuration = new ServiceConfiguration(context, NullLoggerFactory.Instance, new UserContextModel(), new NoCacheProvider(), new DateService());
        var service = new StaffingDemandService(configuration);

        var ranked = (await service.Get(new HospitalStaffingQueryModel())).Items;
        Assert.Equal([MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.DecaturLtacCcn], ranked.Select(x => x.Ccn).ToList());
        Assert.Equal(0.25m, ranked[0].ContractLaborShare);
        Assert.Equal("PEACHTREE GENERAL HOSPITAL", ranked[0].Name);
        Assert.True(ranked[0].PrivateEquity);

        var outlier = Assert.Single((await service.Get(new HospitalStaffingQueryModel { Outliers = true })).Items);
        Assert.Equal(MockEnrichment.HoustonRehabCcn, outlier.Ccn);
        Assert.Null(outlier.Rank);
        Assert.Equal("Voluntary nonprofit, Other", outlier.TypeOfControl);
        Assert.Equal(MockEnrichment.DecaturLtacCcn, Assert.Single((await service.Get(new HospitalStaffingQueryModel { State = "ga", Search = "decatur" })).Items).Ccn);
        Assert.Equal(MockEnrichment.HoustonRehabCcn, (await service.Get(new HospitalStaffingQueryModel { Outliers = true, Order = "ContractLabor,Desc" })).Items[0].Ccn);

        var nursing = Assert.Single((await service.Get(new NursingHomeStaffingQueryModel { State = "ga", Search = "fixture", OwnerFlag = OwnershipFlagConstants.PrivateEquity })).Items);
        Assert.Equal("2026Q2", nursing.Quarter);
        Assert.Equal(0.4m, nursing.ContractShare);
        Assert.Equal([0.1429m, 0.4m], nursing.Trend.Select(x => x.ContractShare).ToList());
        Assert.True(nursing.PrivateEquity);

        var summary = await service.Get(new StaffingSummaryQueryModel());
        Assert.Equal(3, summary.Hospitals.ReportCount);
        Assert.Equal(0.25m, summary.Hospitals.MedianContractLaborShare);
        Assert.Equal(1, summary.Hospitals.OutlierCount);
        Assert.Equal(1, summary.NursingHomes.HomeCount);

        await context.Database.ExecuteSqlRawAsync(Truncate);
    }
}
