using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The cost report and nursing home sections of <c>FacilityModel</c> (plan executive phase 1, G6).</summary>
public class FacilityStaffingServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private const string NursingHomeCcn = "115100";

    private FacilityService Service() => GetService<FacilityService>();

    private static DateTime D(int y, int m, int d) => new(y, m, d, 0, 0, 0, DateTimeKind.Utc);

    private void AddCostReport(string ccn, DateTime begin, DateTime end, long? salaries, long? contract, int fileYear = 2024)
    {
        context.HospitalCostReport.Add(new DbEntity.HospitalCostReport
        {
            Ccn = ccn, ReportRecordNumber = 1, FileYear = fileYear, FiscalYearBegin = begin, FiscalYearEnd = end, IsRural = false, Beds = 120, FteEmployees = 840.5m, InternResidentFte = 12.25m,
            TotalSalaries = salaries, ContractLaborDirectPatientCare = contract, NetIncome = -1500000, TotalCosts = 90000000,
        });
        context.SaveChanges();
    }

    private void AddQuarter(string ccn, string quarter, decimal rnEmployee, decimal rnContract) =>
        context.NursingHomeStaffing.Add(new DbEntity.NursingHomeStaffing
        {
            Ccn = ccn, Quarter = quarter, DaysReported = 91, MeanCensus = 60.5m, RnEmployeeHours = rnEmployee, RnContractHours = rnContract, LpnEmployeeHours = 2, LpnContractHours = 1, AideEmployeeHours = 3, AideContractHours = 0,
        });

    private void AddNursingHomeEnrollment() =>
        context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment
        {
            EnrollmentId = "O20200101000099", FacilityType = FacilityTypeConstants.SkilledNursing, ProviderType = "PART A PROVIDER - SKILLED NURSING FACILITY", Ccn = NursingHomeCcn,
            Npi = "1111111199", PacId = "5000000099", OrganizationName = "FIXTURE NURSING CENTER LLC", OrganizationStructure = "LLC", EnrollmentState = "GA",
        });

    [Fact]
    public async Task Find_WithoutTheFiles_HasNeitherSection()
    {
        var model = await Service().Get(MockEnrichment.PeachtreeGeneralCcn);

        Assert.Null(model.CostReport);
        Assert.Null(model.NursingHome);
    }

    [Fact]
    public async Task Find_ShowsTheLatestCostReport_WithTheContractLaborShare()
    {
        AddCostReport(MockEnrichment.PeachtreeGeneralCcn, D(2022, 7, 1), D(2023, 6, 30), 1, 1);
        AddCostReport(MockEnrichment.PeachtreeGeneralCcn, D(2023, 7, 1), D(2024, 6, 30), 75_000_000, 25_000_000);

        var report = (await Service().Get(MockEnrichment.PeachtreeGeneralCcn)).CostReport!;

        Assert.Equal(new NodaTime.LocalDate(2024, 6, 30), report.FiscalYearEnd);
        Assert.Equal(new NodaTime.LocalDate(2023, 7, 1), report.FiscalYearBegin);
        Assert.Equal(0.25m, report.ContractLaborShare);
        Assert.Equal(120, report.Beds);
        Assert.Equal(840.5m, report.FteEmployees);
        Assert.Equal(-1500000, report.NetIncome);
        Assert.Equal(2024, report.FileYear);
        Assert.Null((await Service().Get(MockEnrichment.DecaturLtacCcn)).CostReport);
    }

    [Theory]
    [InlineData(null, 5L)]
    [InlineData(5L, null)]
    [InlineData(0L, 0L)]
    public async Task Find_ContractLaborShare_IsNullWhenAFigureIsMissingOrTheTotalIsNotPositive(long? salaries, long? contract)
    {
        AddCostReport(MockEnrichment.PeachtreeGeneralCcn, D(2023, 7, 1), D(2024, 6, 30), salaries, contract);

        Assert.Null((await Service().Get(MockEnrichment.PeachtreeGeneralCcn)).CostReport!.ContractLaborShare);
    }

    [Fact]
    public async Task Find_NursingHome_ShowsTheProfileAndTheLatestFourQuartersOldestFirst()
    {
        AddNursingHomeEnrollment();
        context.NursingHomeProfile.Add(new DbEntity.NursingHomeProfile
        {
            Ccn = NursingHomeCcn, OwnershipType = "For profit - Corporation", CertifiedBeds = 85, ChainId = 419, ChainName = "FIXTURE CARE GROUP", ChainFacilityCount = 12, OverallRating = 2, StaffingRating = 3,
            TotalNurseHoursPerResidentDay = 3.9m, TotalNursingTurnover = 44.9m, RnTurnover = 52.1m, AdministratorsLeft = 2, ChangedOwnershipLast12Months = true, ProcessingDate = D(2026, 10, 1),
        });
        foreach (var quarter in new[] { "2025Q3", "2025Q4", "2026Q1", "2026Q2", "2025Q2" })
        {
            AddQuarter(NursingHomeCcn, quarter, 10, 5);
        }

        context.SaveChanges();

        var model = await Service().Get(NursingHomeCcn);
        var home = model.NursingHome!;

        Assert.Equal(FacilityTypeConstants.SkilledNursing, model.FacilityType);
        Assert.Null(model.CostReport);
        Assert.True(home.HasProviderInfo);
        Assert.Equal("FIXTURE CARE GROUP", home.ChainName);
        Assert.Equal(12, home.ChainFacilityCount);
        Assert.Equal(2, home.OverallRating);
        Assert.Equal(3, home.StaffingRating);
        Assert.Equal(44.9m, home.TotalNursingTurnover);
        Assert.True(home.ChangedOwnershipLast12Months);
        Assert.Equal(new NodaTime.LocalDate(2026, 10, 1), home.ProcessingDate);
        Assert.Equal(["2025Q3", "2025Q4", "2026Q1", "2026Q2"], home.Staffing.Select(x => x.Quarter).ToList());
        Assert.Equal(10, home.Staffing[0].RnEmployeeHours);
        Assert.Equal(5, home.Staffing[0].RnContractHours);
    }

    [Fact]
    public async Task Find_NursingHome_WithOnlyStaffing_HasNoProviderInfo_AndWithNeitherIsNull()
    {
        AddNursingHomeEnrollment();
        AddQuarter(NursingHomeCcn, "2026Q2", 10, 5);
        context.SaveChanges();

        var home = (await Service().Get(NursingHomeCcn)).NursingHome!;

        Assert.False(home.HasProviderInfo);
        Assert.Null(home.OverallRating);
        Assert.Single(home.Staffing);
        Assert.Null((await Service().Get(MockEnrichment.HoustonRehabCcn)).NursingHome);
    }
}
