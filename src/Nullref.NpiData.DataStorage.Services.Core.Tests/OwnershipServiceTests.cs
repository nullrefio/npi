using Nullref.Common.ModelBases.Exceptions;
using Nullref.NpiData.DataStorage.Services.Core.Features.Facility.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.MapPoint.Services;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Models;
using Nullref.NpiData.DataStorage.Services.Core.Features.Ownership.Services;
using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>
/// The neutral ownership explorer (executive phase 1, G5). The mock data has two enrolled facilities: PEACHTREE GENERAL HOSPITAL LLC (hospital; owners: FIXTURE HEALTH HOLDINGS
/// 60% holding/for profit, FIXTURE CAPITAL PARTNERS 40% private equity/for profit, two people) and DECATUR LTAC LLC (long-term care; owned 100% by FIXTURE HEALTH HOLDINGS).
/// </summary>
public class OwnershipServiceTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    private OwnershipService Service() => GetService<OwnershipService>();

    private static OwnershipFlagCountModel Count(OwnershipSummaryModel model, OwnershipFlagConstants flag, FacilityTypeConstants type)
        => model.Flags.Single(x => x.Flag == flag && x.FacilityType == type);

    [Fact]
    public async Task Summary_CountsYesNoAndNotPublishedPerFlagAndType()
    {
        var model = await Service().Get(new OwnershipSummaryQueryModel());

        Assert.Equal(2, model.FacilityCount);
        Assert.Equal(2, model.Types.Sum(x => x.Count));
        var pe = Count(model, OwnershipFlagConstants.PrivateEquity, FacilityTypeConstants.Hospital);
        Assert.Equal((1, 0, 0), (pe.Yes, pe.No, pe.NotPublished));
        var peLtc = Count(model, OwnershipFlagConstants.PrivateEquity, FacilityTypeConstants.LongTermCare);
        Assert.Equal((0, 1, 0), (peLtc.Yes, peLtc.No, peLtc.NotPublished));
        Assert.All(model.Flags, x => Assert.Equal(model.Types.Single(t => t.FacilityType == x.FacilityType).Count, x.Yes + x.No + x.NotPublished));
    }

    [Fact]
    public async Task Summary_AFacilityWithOnlyPeopleOwners_IsNotPublished_NotNo()
    {
        context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment { EnrollmentId = "O20200101000003", FacilityType = FacilityTypeConstants.Hospice, Ccn = "119999", Npi = "1999999999", PacId = "5000000003", OrganizationName = "HOSPICE ONE", EnrollmentState = "GA" });
        context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment { EnrollmentId = "O20200101000004", FacilityType = FacilityTypeConstants.Hospice, Ccn = "119998", Npi = "1999999998", PacId = "5000000004", OrganizationName = "HOSPICE TWO", EnrollmentState = "GA" });
        context.FacilityOwner.Add(new DbEntity.FacilityOwner { EnrollmentId = "O20200101000003", FacilityType = FacilityTypeConstants.Hospice, OwnerPacId = "0100000090", OwnerType = OwnerTypeConstants.Individual, OwnerName = "A PERSON", RoleCode = "34", Role = "5% OR GREATER DIRECT OWNERSHIP INTEREST" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var model = await Service().Get(new OwnershipSummaryQueryModel { FacilityType = FacilityTypeConstants.Hospice });

        Assert.Equal(2, model.FacilityCount);
        var pe = Count(model, OwnershipFlagConstants.PrivateEquity, FacilityTypeConstants.Hospice);
        Assert.Equal((0, 0, 2), (pe.Yes, pe.No, pe.NotPublished));
    }

    [Fact]
    public async Task Summary_ForOneState_CountsOnlyThatState()
    {
        Assert.Equal(2, (await Service().Get(new OwnershipSummaryQueryModel { State = "ga" })).FacilityCount);
        Assert.Equal(0, (await Service().Get(new OwnershipSummaryQueryModel { State = "TX" })).FacilityCount);
    }

    [Fact]
    public async Task Summary_AnUnknownState_IsRejected()
    {
        await Assert.ThrowsAnyAsync<Exception>(() => Service().Get(new OwnershipSummaryQueryModel { State = "ZZZ" }));
    }

    [Fact]
    public async Task Owners_ListsOrganizationsOnly_MostFacilitiesFirst()
    {
        var page = await Service().Get(new OwnerListQueryModel());

        Assert.Equal([MockEnrichment.SharedOwnerPacId, MockEnrichment.PrivateEquityOwnerPacId], page.Items.Select(x => x.OwnerPacId).ToList());
        Assert.Equal([2, 1], page.Items.Select(x => x.FacilityCount).ToList());
        Assert.DoesNotContain(page.Items, x => x.OwnerPacId is "0100000010" or "0100000011");
        Assert.True(page.Items[1].IsPrivateEquity);
        Assert.False(page.Items[0].IsPrivateEquity);
        Assert.Equal([FacilityTypeConstants.Hospital, FacilityTypeConstants.LongTermCare], page.Items[0].Types.Select(x => x.FacilityType).OrderBy(x => (int)x).ToList());
    }

    [Fact]
    public async Task Owners_FilteredByFlagAndType()
    {
        var pe = await Service().Get(new OwnerListQueryModel { Flag = OwnershipFlagConstants.PrivateEquity });
        Assert.Equal(MockEnrichment.PrivateEquityOwnerPacId, Assert.Single(pe.Items).OwnerPacId);

        var ltc = await Service().Get(new OwnerListQueryModel { FacilityType = FacilityTypeConstants.LongTermCare });
        var row = Assert.Single(ltc.Items);
        Assert.Equal(MockEnrichment.SharedOwnerPacId, row.OwnerPacId);
        Assert.Equal(1, row.FacilityCount);
    }

    [Fact]
    public async Task Owners_SearchByNameWord()
    {
        var page = await Service().Get(new OwnerListQueryModel { Search = "capital" });

        Assert.Equal(MockEnrichment.PrivateEquityOwnerPacId, Assert.Single(page.Items).OwnerPacId);
    }

    [Fact]
    public async Task Owner_HasTheFacilitiesWithRolesAndPercents()
    {
        var model = await Service().Get(MockEnrichment.SharedOwnerPacId);

        Assert.Equal("FIXTURE HEALTH HOLDINGS LLC", model.Name);
        Assert.Equal(2, model.FacilityCount);
        Assert.Equal(2, model.Facilities.Count);
        Assert.False(model.FacilitiesTruncated);
        Assert.True(model.IsHoldingCompany);
        Assert.False(model.IsPrivateEquity);
        Assert.Equal(["GA"], model.States.Select(x => x.Label).ToList());
        Assert.Equal(2, model.States[0].Count);
        var hospital = model.Facilities.Single(x => x.Ccn == MockEnrichment.PeachtreeGeneralCcn);
        Assert.Equal(60m, hospital.OwnershipPercent);
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, model.Points.Single(x => x.Ccn == MockEnrichment.PeachtreeGeneralCcn).Ccn);
        Assert.True(hospital.IsFinancialInterest);
    }

    [Fact]
    public async Task Owner_APersonOrAnUnknownPacId_IsNotFound()
    {
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("0100000010"));
        await Assert.ThrowsAsync<EntityNotFoundException>(() => Service().Get("0999999999"));
    }

    [Fact]
    public async Task Owner_ANonOwnershipRole_IsLabeledNotAnInterest()
    {
        context.FacilityOwner.Add(new DbEntity.FacilityOwner { EnrollmentId = "O20200101000002", FacilityType = FacilityTypeConstants.LongTermCare, OwnerPacId = MockEnrichment.PrivateEquityOwnerPacId, OwnerType = OwnerTypeConstants.Organization, OwnerName = "FIXTURE CAPITAL PARTNERS LP", RoleCode = "40", Role = "OFFICER" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var model = await Service().Get(MockEnrichment.PrivateEquityOwnerPacId);

        Assert.False(model.Facilities.Single(x => x.RoleCode == "40").IsFinancialInterest);
        Assert.True(model.Facilities.Single(x => x.RoleCode == "35").IsFinancialInterest);
    }

    [Fact]
    public async Task Owner_APaddedAndAShortPacId_ResolveToTheSameOwner()
    {
        Assert.Equal(MockEnrichment.SharedOwnerPacId, (await Service().Get("100000001")).OwnerPacId);
    }

    [Fact]
    public async Task MapPoints_OwnershipLayer_PlacesFacilitiesWithAYesOwner()
    {
        var service = GetService<MapPointService>();

        var all = (await service.Get(new OwnershipMapPointQueryModel())).Items;
        var pe = (await service.Get(new OwnershipMapPointQueryModel { Flag = OwnershipFlagConstants.PrivateEquity })).Items;

        Assert.Contains(all, x => x.Ccn == MockEnrichment.PeachtreeGeneralCcn);
        Assert.Equal(MockEnrichment.PeachtreeGeneralCcn, Assert.Single(pe).Ccn);
    }

    [Fact]
    public async Task Facility_AnEnrolledCcnWithoutAFacilityRow_FallsBackToTheEnrollment()
    {
        context.FacilityEnrollment.Add(new DbEntity.FacilityEnrollment { EnrollmentId = "O20200101000005", FacilityType = FacilityTypeConstants.HomeHealth, Ccn = "117777", Npi = "1999999997", PacId = "5000000005", OrganizationName = "HOME HEALTH ONE", EnrollmentState = "GA" });
        await context.SaveChangesAsync();
        context.ChangeTracker.Clear();

        var model = await GetService<FacilityService>().Get("117777");

        Assert.Equal("HOME HEALTH ONE", model.Name);
        Assert.Equal(FacilityTypeConstants.HomeHealth, model.FacilityType);
        Assert.NotNull(model.Enrollment);
        await Assert.ThrowsAsync<EntityNotFoundException>(() => GetService<FacilityService>().Get("118888"));
    }
}
