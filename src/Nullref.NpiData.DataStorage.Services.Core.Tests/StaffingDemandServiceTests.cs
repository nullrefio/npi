using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.StaffingDemand.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// Staffing demand (executive release, V5.2). The mock data lists PEACHTREE GENERAL HOSPITAL (GA, 4 stars; owners marked private equity and holding company), DECATUR LONG TERM ACUTE
/// CARE (GA; owner marked holding company only) and HOUSTON REHABILITATION INSTITUTE (TX).
/// </summary>
public class StaffingDemandServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private const string HomeCcn = "115100";
    private const string OtherHomeCcn = "115200";

    private StaffingDemandService Service() => GetService<StaffingDemandService>();

    private static DateTime D(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private void AddReport(string ccn, long? salaries, long? contract, DateTime? end = null, long record = 1)
    {
        context.HospitalCostReport.Add(new DbEntity.HospitalCostReport
        {
            Ccn = ccn, ReportRecordNumber = record, FileYear = 2024, FiscalYearBegin = D(2023, 7, 1), FiscalYearEnd = end ?? D(2024, 6, 30), ProviderTypeCode = 1, TypeOfControlCode = 2, Beds = 100,
            FteEmployees = 500m, InternResidentFte = 5m, TotalSalaries = salaries, ContractLaborDirectPatientCare = contract,
        });
        context.SaveChanges();
    }

    private void AddHome(string ccn, string name, string state, string quarter, decimal employee, decimal contract, int? chainId = null, decimal? turnover = null)
    {
        if (!context.FacilityEnrollment.Any(e => e.Ccn == ccn))
        {
            context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment
            {
                EnrollmentId = "O2020" + ccn, FacilityType = FacilityTypeConstants.SkilledNursing, ProviderType = "PART A PROVIDER - SKILLED NURSING FACILITY", Ccn = ccn,
                Npi = "11" + ccn + "99", PacId = "50" + ccn + "99", OrganizationName = name, OrganizationStructure = "LLC", EnrollmentState = state,
            });
            context.NursingHomeProfile.Add(new DbEntity.NursingHomeProfile { Ccn = ccn, ChainId = chainId, ChainName = chainId == null ? null : "FIXTURE CARE GROUP", StaffingRating = 3, TotalNursingTurnover = turnover, CertifiedBeds = 80 });
        }

        context.NursingHomeStaffing.Add(new DbEntity.NursingHomeStaffing
        {
            Ccn = ccn, Quarter = quarter, DaysReported = 91, MeanCensus = 60m, RnEmployeeHours = employee, RnContractHours = contract, LpnEmployeeHours = 0, LpnContractHours = 0, AideEmployeeHours = 0, AideContractHours = 0,
        });
        context.SaveChanges();
    }

    [Fact]
    public async Task Hospitals_WithoutTheFile_AreEmpty()
    {
        var page = await Service().Get(new HospitalStaffingQueryModel());

        Assert.Empty(page.Items);
        Assert.Equal(0, page.TotalItems);
        Assert.Equal(0, (await Service().Get(new StaffingSummaryQueryModel())).Hospitals.ReportCount);
    }

    [Fact]
    public async Task Hospitals_AreRankedByShareDescending_WithTheLookupAndFlags()
    {
        AddReport(MockEnrichment.DecaturLtacCcn, 90_000_000, 10_000_000);
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 75_000_000, 25_000_000);

        var items = (await Service().Get(new HospitalStaffingQueryModel())).Items;

        Assert.Equal([MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.DecaturLtacCcn], items.Select(x => x.Ccn).ToList());
        Assert.Equal([1, 2], items.Select(x => x.Rank!.Value).ToList());
        var first = items[0];
        Assert.Equal(0.25m, first.ContractLaborShare);
        Assert.Equal(25_000_000, first.ContractLabor);
        Assert.Equal("PEACHTREE GENERAL HOSPITAL", first.Name);
        Assert.Equal("GA", first.State);
        Assert.Equal(4, first.StarRating);
        Assert.Equal("Voluntary nonprofit, Other", first.TypeOfControl);
        Assert.Equal(100, first.Beds);
        Assert.True(first.PrivateEquity);
        Assert.True(first.HoldingCompany);
        Assert.Equal([MockEnrichment.SharedOwnerPacId, MockEnrichment.PrivateEquityOwnerPacId], first.FlaggedOwners.Select(x => x.OwnerPacId).OrderBy(x => x, StringComparer.Ordinal).ToList());
        Assert.False(items[1].PrivateEquity);
        Assert.True(items[1].HoldingCompany);
        Assert.False(first.IsOutlier);
        Assert.Null(first.Note);
    }

    [Fact]
    public async Task Hospitals_AboveTheOutlierThreshold_AreListedApartWithANote_AndNoRank()
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 75_000_000, 25_000_000);
        AddReport(MockEnrichment.HoustonRehabCcn, 57_000_000, 43_000_000);

        var ranked = (await Service().Get(new HospitalStaffingQueryModel())).Items;
        var outliers = (await Service().Get(new HospitalStaffingQueryModel { Outliers = true })).Items;

        Assert.Equal([MockEnrichment.PeachtreeGeneralCcn], ranked.Select(x => x.Ccn).ToList());
        var outlier = Assert.Single(outliers);
        Assert.Equal(MockEnrichment.HoustonRehabCcn, outlier.Ccn);
        Assert.True(outlier.IsOutlier);
        Assert.Null(outlier.Rank);
        Assert.Equal(StaffingDemandService.OutlierNote, outlier.Note);
    }

    [Theory]
    [InlineData(0.25, false)]
    [InlineData(0.2501, true)]
    public async Task Hospitals_TheOutlierRule_IsAShareAboveTwentyFivePercent(double share, bool outlier)
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, (long)Math.Round(1_000_000 * (1 - share)), (long)Math.Round(1_000_000 * share));
        var model = new HospitalStaffingQueryModel { Outliers = outlier };

        Assert.Single((await Service().Get(model)).Items);
    }

    [Fact]
    public async Task Hospitals_LeaveOutThoseWithoutBothFigures()
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 80_000_000, 20_000_000, D(2024, 6, 30), record: 2);
        AddReport(MockEnrichment.DecaturLtacCcn, null, 5);
        AddReport(MockEnrichment.HoustonRehabCcn, 0, 0);

        var items = (await Service().Get(new HospitalStaffingQueryModel())).Items;

        var only = Assert.Single(items);
        Assert.Equal(0.2m, only.ContractLaborShare);
    }

    [Fact]
    public async Task Hospitals_FilterByState_AndSortByDollars()
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 95_000_000, 5_000_000);
        AddReport(MockEnrichment.DecaturLtacCcn, 9_000_000, 1_000_000);
        AddReport(MockEnrichment.HoustonRehabCcn, 40_000_000, 10_000_000);

        var georgia = (await Service().Get(new HospitalStaffingQueryModel { State = "ga" })).Items;
        var byDollars = (await Service().Get(new HospitalStaffingQueryModel { Order = "ContractLabor,Desc" })).Items;

        Assert.Equal([MockEnrichment.DecaturLtacCcn, MockEnrichment.PeachtreeGeneralCcn], georgia.Select(x => x.Ccn).ToList());
        Assert.Equal([MockEnrichment.HoustonRehabCcn, MockEnrichment.PeachtreeGeneralCcn, MockEnrichment.DecaturLtacCcn], byDollars.Select(x => x.Ccn).ToList());
        Assert.Empty((await Service().Get(new HospitalStaffingQueryModel { State = "ZZ" })).Items);
    }

    [Fact]
    public async Task Hospitals_FilterByCbsa_ThroughTheZipCodeOfTheFacility()
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 90, 10);
        AddReport(MockEnrichment.HoustonRehabCcn, 80, 20);

        var atlanta = (await Service().Get(new HospitalStaffingQueryModel { Cbsa = "12060" })).Items;

        // the mock facilities share one ZIP code, so both are in the Atlanta area; another area has none
        Assert.Equal([MockEnrichment.HoustonRehabCcn, MockEnrichment.PeachtreeGeneralCcn], atlanta.Select(x => x.Ccn).ToList());
        Assert.Empty((await Service().Get(new HospitalStaffingQueryModel { Cbsa = "12420" })).Items);
        Assert.Empty((await Service().Get(new HospitalStaffingQueryModel { Cbsa = "99999" })).Items);
    }

    [Fact]
    public async Task Hospitals_APageHoldsTheRanksOfItsOffset()
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 90, 10);
        AddReport(MockEnrichment.DecaturLtacCcn, 85, 15);
        AddReport(MockEnrichment.HoustonRehabCcn, 80, 20);

        var page = await Service().Get(new HospitalStaffingQueryModel { PageNumber = 2, PageSize = 2 });

        Assert.Equal(3, page.TotalItems);
        Assert.Equal(3, Assert.Single(page.Items).Rank);
    }

    [Fact]
    public async Task NursingHomes_UseTheLatestQuarter_WithTheTrendOldestFirst()
    {
        foreach (var (quarter, employee, contract) in new[] { ("2025Q2", 90m, 10m), ("2025Q3", 80m, 20m), ("2025Q4", 70m, 30m), ("2026Q1", 60m, 40m), ("2026Q2", 50m, 50m) })
        {
            AddHome(HomeCcn, "FIXTURE NURSING CENTER LLC", "GA", quarter, employee, contract, chainId: 419, turnover: 44.9m);
        }

        var home = Assert.Single((await Service().Get(new NursingHomeStaffingQueryModel())).Items);

        Assert.Equal("2026Q2", home.Quarter);
        Assert.Equal(0.5m, home.ContractShare);
        Assert.Equal(50m, home.ContractHours);
        Assert.Equal(1, home.Rank);
        Assert.Equal("FIXTURE NURSING CENTER LLC", home.Name);
        Assert.Equal("GA", home.State);
        Assert.Equal(419, home.ChainId);
        Assert.Equal(44.9m, home.TotalNursingTurnover);
        Assert.Equal(3, home.StaffingRating);
        Assert.Equal(["2025Q3", "2025Q4", "2026Q1", "2026Q2"], home.Trend.Select(x => x.Quarter).ToList());
        Assert.Equal([0.2m, 0.3m, 0.4m, 0.5m], home.Trend.Select(x => x.ContractShare).ToList());
    }

    [Fact]
    public async Task NursingHomes_AreRankedByShare_AndFilterByStateAndChain()
    {
        AddHome(HomeCcn, "HOME ONE", "GA", "2026Q2", 90, 10, chainId: 419);
        AddHome(OtherHomeCcn, "HOME TWO", "TX", "2026Q2", 70, 30);

        var all = (await Service().Get(new NursingHomeStaffingQueryModel())).Items;
        var texas = (await Service().Get(new NursingHomeStaffingQueryModel { State = "tx" })).Items;
        var chain = (await Service().Get(new NursingHomeStaffingQueryModel { ChainId = 419 })).Items;

        Assert.Equal([OtherHomeCcn, HomeCcn], all.Select(x => x.Ccn).ToList());
        Assert.Equal([OtherHomeCcn], texas.Select(x => x.Ccn).ToList());
        Assert.Equal([HomeCcn], chain.Select(x => x.Ccn).ToList());
        Assert.Empty((await Service().Get(new NursingHomeStaffingQueryModel { ChainId = 1 })).Items);
    }

    [Fact]
    public async Task NursingHomes_ADifferentQuarterIsNotListed_AndNoHoursIsNotListed()
    {
        AddHome(HomeCcn, "HOME ONE", "GA", "2026Q1", 90, 10);
        AddHome(OtherHomeCcn, "HOME TWO", "GA", "2026Q2", 0, 0);

        Assert.Empty((await Service().Get(new NursingHomeStaffingQueryModel())).Items);
        Assert.Empty((await GetService<StaffingDemandService>().Get(new NursingHomeStaffingQueryModel { State = "ZZ" })).Items);
    }

    [Fact]
    public async Task NursingHomes_OwnerFlag_KeepsTheHomesWhoseOwnerCmsMarksYes()
    {
        AddHome(HomeCcn, "HOME ONE", "GA", "2026Q2", 90, 10);
        AddHome(OtherHomeCcn, "HOME TWO", "GA", "2026Q2", 70, 30);
        context.FacilityOwner.Add(new DbEntity.FacilityOwner
        {
            EnrollmentId = "O2020" + HomeCcn, FacilityType = FacilityTypeConstants.SkilledNursing, OwnerPacId = "0100000099", OwnerType = OwnerTypeConstants.Organization, OwnerName = "FIXTURE CAPITAL",
            RoleCode = "34", Role = "5% OR GREATER DIRECT OWNERSHIP INTEREST", IsPrivateEquity = true,
        });
        context.SaveChanges();

        var flagged = (await Service().Get(new NursingHomeStaffingQueryModel { OwnerFlag = OwnershipFlagConstants.PrivateEquity })).Items;

        var home = Assert.Single(flagged);
        Assert.Equal(HomeCcn, home.Ccn);
        Assert.True(home.PrivateEquity);
    }

    [Fact]
    public async Task Summary_HasMediansAndCounts_AndSuppressesSmallStates()
    {
        AddReport(MockEnrichment.PeachtreeGeneralCcn, 90, 10);
        AddReport(MockEnrichment.DecaturLtacCcn, 70, 30);
        AddReport(MockEnrichment.HoustonRehabCcn, 50, 50);
        AddHome(HomeCcn, "HOME ONE", "GA", "2026Q2", 90, 10, turnover: 40m);
        AddHome(OtherHomeCcn, "HOME TWO", "TX", "2026Q2", 70, 30, turnover: 60m);

        var summary = await Service().Get(new StaffingSummaryQueryModel());

        Assert.Equal(3, summary.Hospitals.ReportCount);
        Assert.Equal(0.3m, summary.Hospitals.MedianContractLaborShare);
        Assert.Equal(2, summary.Hospitals.AboveTwentyPercentCount);
        Assert.Equal(2, summary.Hospitals.OutlierCount);
        Assert.Equal(2024, summary.Hospitals.FileYear);
        Assert.Equal(2, summary.NursingHomes.HomeCount);
        Assert.Equal(0.2m, summary.NursingHomes.MedianContractShare);
        Assert.Equal(1, summary.NursingHomes.AboveTwentyPercentCount);
        Assert.Equal(50m, summary.NursingHomes.MedianTotalNursingTurnover);
        Assert.Equal("2026Q2", summary.NursingHomes.Quarter);
        Assert.Equal(["GA", "TX"], summary.States.Select(x => x.State).ToList());
        Assert.All(summary.States, x => Assert.Null(x.HospitalMedianContractShare));
        Assert.Equal(2, summary.States.Single(x => x.State == "GA").HospitalCount);

        var georgia = await Service().Get(new StaffingSummaryQueryModel { State = "ga" });
        Assert.Equal("GA", georgia.State);
        Assert.Equal(2, georgia.Hospitals.ReportCount);
        Assert.Empty(georgia.States);
    }

    [Fact]
    public async Task Queries_RejectABadStateOrPageSize()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new HospitalStaffingQueryModel { State = "ZZZ" }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new NursingHomeStaffingQueryModel { Cbsa = "12" }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new HospitalStaffingQueryModel { PageSize = 51 }));
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new NursingHomeStaffingQueryModel { OwnerFlag = OwnershipFlagConstants.ForProfit }));
    }
}
