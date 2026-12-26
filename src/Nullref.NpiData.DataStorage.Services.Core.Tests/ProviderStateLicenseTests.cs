using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The state board enrichment (E8): licenses NPPES lists, matched to the TX and CA boards' own data.</summary>
public class ProviderStateLicenseTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    [Fact]
    public async Task Find_LicenseInABoardFile_CarriesTheBoardsOwnStatusAndDates()
    {
        // NPPES lists 50505, the board file has 0050505: the same license once normalized, and the number shown is the one NPPES lists
        var license = Assert.Single((await ProviderService().Get(MockNpis.SmithRobertDallas)).StateLicenses!);

        Assert.True(license.Found);
        Assert.Equal("TX", license.LicenseStateCode);
        Assert.Equal("50505", license.LicenseNumber);
        Assert.Equal("Texas Medical Board", license.Board);
        Assert.Equal("Physician and Surgeon", license.LicenseType);
        Assert.Equal("Active", license.Status);
        Assert.Equal(new NodaTime.LocalDate(2001, 5, 1), license.IssueDate);
        Assert.Equal(new NodaTime.LocalDate(2027, 6, 30), license.ExpirationDate);
        Assert.False(license.HasPublicDiscipline);
        Assert.Null(license.DisciplineSummary);
    }

    [Fact]
    public async Task Find_PublicDiscipline_IsTheBoardsTextVerbatim()
    {
        var license = Assert.Single((await ProviderService().Get(MockNpis.NguyenLinhMdDots)).StateLicenses!);

        Assert.True(license.HasPublicDiscipline);
        Assert.Equal("Board order: reprimand and fine", license.DisciplineSummary);
    }

    [Fact]
    public async Task Find_NoExpiryInTheBoardFile_HasNullExpiryAndTheStatusAsWritten()
    {
        var license = Assert.Single((await ProviderService().Get(MockNpis.KimGraceCardio)).StateLicenses!);

        Assert.Equal("Inactive", license.Status);
        Assert.Null(license.ExpirationDate);
    }

    [Fact]
    public async Task Find_LicenseTheBoardDoesNotKnow_IsNotFoundNeverInvalid()
    {
        var license = Assert.Single((await ProviderService().Get(MockNpis.JonesMaria)).StateLicenses!);

        Assert.False(license.Found);
        Assert.Equal("TX", license.LicenseStateCode);
        Assert.Equal("44444", license.LicenseNumber);
        Assert.Null(license.Status);
        Assert.Null(license.Board);
    }

    [Fact]
    public async Task Find_WashingtonLicense_MatchesAcrossTheOldAndNewNumberFormats()
    {
        // NPPES lists PT00174894 (the older form); the Department's file has PT.PT.00174894 (the form since March 2026)
        var license = Assert.Single((await ProviderService().Get(MockNpis.TaylorAlex)).StateLicenses!);

        Assert.True(license.Found);
        Assert.Equal("WA", license.LicenseStateCode);
        Assert.Equal("PT00174894", license.LicenseNumber);
        Assert.Equal("Washington State Department of Health", license.Board);
        Assert.Equal("Physical Therapist License", license.LicenseType);
        Assert.Equal(new NodaTime.LocalDate(2027, 1, 15), license.ExpirationDate);
    }

    [Fact]
    public async Task Find_LicenseInAStateWithNoBoardData_HasNoEntryAtAll()
    {
        // SMITH Jane is licensed in GA only; no GA board file is loaded, so nothing is said about it
        Assert.Null((await ProviderService().Get(MockNpis.SmithJane)).StateLicenses);
    }

    [Fact]
    public async Task Batch_AttachesPerProvider()
    {
        var items = (await ProviderService().Get(new ProviderBatchQueryModel { NpiFilter = [MockNpis.SmithRobertDallas, MockNpis.JonesMaria, MockNpis.SmithJane] })).Items;

        Assert.True(items.Single(x => x.Npi == MockNpis.SmithRobertDallas).StateLicenses![0].Found);
        Assert.False(items.Single(x => x.Npi == MockNpis.JonesMaria).StateLicenses![0].Found);
        Assert.Null(items.Single(x => x.Npi == MockNpis.SmithJane).StateLicenses);
    }
}
