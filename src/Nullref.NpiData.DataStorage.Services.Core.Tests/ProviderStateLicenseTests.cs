using Nullref.NpiData.MockData;

namespace Nullref.NpiData.DataStorage.Services.Core.Tests;

/// <summary>The state board enrichment (E8): licences NPPES lists, matched to the TX and CA boards' own data.</summary>
public class ProviderStateLicenseTests(ITestOutputHelper outputHelper) : TestBase(outputHelper)
{
    [Fact]
    public async Task Find_LicenceInABoardFile_CarriesTheBoardsOwnStatusAndDates()
    {
        // NPPES lists 50505, the board file has 0050505: the same licence once normalised, and the number shown is the one NPPES lists
        var licence = Assert.Single((await ProviderService().Get(MockNpis.SmithRobertDallas)).StateLicenses!);

        Assert.True(licence.Found);
        Assert.Equal("TX", licence.LicenseStateCode);
        Assert.Equal("50505", licence.LicenseNumber);
        Assert.Equal("Texas Medical Board", licence.Board);
        Assert.Equal("Physician and Surgeon", licence.LicenseType);
        Assert.Equal("Active", licence.Status);
        Assert.Equal(new NodaTime.LocalDate(2001, 5, 1), licence.IssueDate);
        Assert.Equal(new NodaTime.LocalDate(2027, 6, 30), licence.ExpirationDate);
        Assert.False(licence.HasPublicDiscipline);
        Assert.Null(licence.DisciplineSummary);
    }

    [Fact]
    public async Task Find_PublicDiscipline_IsTheBoardsTextVerbatim()
    {
        var licence = Assert.Single((await ProviderService().Get(MockNpis.NguyenLinhMdDots)).StateLicenses!);

        Assert.True(licence.HasPublicDiscipline);
        Assert.Equal("Board order: reprimand and fine", licence.DisciplineSummary);
    }

    [Fact]
    public async Task Find_NoExpiryInTheBoardFile_HasNullExpiryAndTheStatusAsWritten()
    {
        var licence = Assert.Single((await ProviderService().Get(MockNpis.KimGraceCardio)).StateLicenses!);

        Assert.Equal("Inactive", licence.Status);
        Assert.Null(licence.ExpirationDate);
    }

    [Fact]
    public async Task Find_LicenceTheBoardDoesNotKnow_IsNotFoundNeverInvalid()
    {
        var licence = Assert.Single((await ProviderService().Get(MockNpis.JonesMaria)).StateLicenses!);

        Assert.False(licence.Found);
        Assert.Equal("TX", licence.LicenseStateCode);
        Assert.Equal("44444", licence.LicenseNumber);
        Assert.Null(licence.Status);
        Assert.Null(licence.Board);
    }

    [Fact]
    public async Task Find_LicenceInAStateWithNoBoardData_HasNoEntryAtAll()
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
