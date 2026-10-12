using Nullref.NpiData.DataStorage.Entity;

namespace Nullref.NpiData.Import.Tests;

public class NppesRowMapperTests
{
    [Fact]
    public void MapAll_Sample_RejectsExactlyTheBrokenRows()
    {
        var all = Sample.MapAll();

        var rejected = all.Select((x, i) => (Row: i + 1, x.Rejection)).Where(x => x.Rejection is not null).Select(x => x.Row).ToList();
        // 12 bad NPI, 13 bad date, 14 bad entity type, 15 bad sex code, 18 short row
        Assert.Equal([12, 13, 14, 15, 18], rejected);
    }

    [Fact]
    public void Map_Individual_FillsKeptColumnsAndDerivedOnes()
    {
        var p = Sample.Row("1000000001");

        Assert.Equal(NpiEntityTypeConstants.Individual, p.EntityType);
        Assert.Equal("Smith", p.LastName);
        Assert.Equal("Jane", p.FirstName);
        Assert.Equal(ProviderSexConstants.Female, p.Sex);
        Assert.Equal("M.D.", p.Credential);
        Assert.Equal("MD", p.CredentialNormalized);
        Assert.Equal("303421234", p.PracticePostalCode);
        Assert.Equal("30342", p.PracticePostalCode5);
        Assert.Equal("4045551234", p.PracticePhone);
        Assert.Equal(new DateTime(2005, 5, 23, 0, 0, 0, DateTimeKind.Utc), p.EnumerationDate);
        Assert.Equal("207Q00000X", p.PrimaryTaxonomyCode);
        var slot = Assert.Single(p.Taxonomies);
        Assert.Equal(new NppesTaxonomy(1, "207Q00000X", "12345", "GA", true), slot);
        Assert.Equal(44, p.SourceHash.Length);
    }

    [Fact]
    public void Map_Organization_HasNameAndOfficial()
    {
        var p = Sample.Row("1000000002");

        Assert.Equal(NpiEntityTypeConstants.Organization, p.EntityType);
        Assert.Equal("ACME CLINIC LLC", p.OrganizationName);
        Assert.Null(p.LastName);
        Assert.Equal("Jones", p.AuthorizedOfficialLastName);
        Assert.Equal("5125550100", p.AuthorizedOfficialPhone);
    }

    [Fact]
    public void Map_DeactivatedNpiOnlyRow_IsKeptWithUnknownType()
    {
        var p = Sample.Row("1000000003");

        Assert.Equal(NpiEntityTypeConstants.Unknown, p.EntityType);
        Assert.Equal(new DateTime(2020, 6, 30, 0, 0, 0, DateTimeKind.Utc), p.DeactivationDate);
        Assert.Empty(p.Taxonomies);
        Assert.Null(p.PrimaryTaxonomyCode);
    }

    [Fact]
    public void Map_MultipleSlots_PrimaryIsTheFlaggedOne()
    {
        var p = Sample.Row("1000000005");

        Assert.Equal(3, p.Taxonomies.Count);
        Assert.Equal("208D00000X", p.PrimaryTaxonomyCode);
        Assert.Equal([1, 2, 3], p.Taxonomies.Select(x => x.Slot));
        Assert.Equal(["FL"], p.Taxonomies.Where(x => x.LicenseStateCode is not null && x.Slot == 2).Select(x => x.LicenseStateCode));
    }

    [Fact]
    public void Map_Unavailable_BecomesNull()
    {
        var p = Sample.Row("1000000006");

        Assert.Null(p.LastName);
        Assert.Null(p.MiddleName);
        Assert.Null(p.Credential);
        Assert.Null(p.CredentialNormalized);
    }

    [Fact]
    public void Map_ForeignAddress_HasNoPostalCode5()
    {
        var p = Sample.Row("1000000007");

        Assert.Equal("M5V 2T6", p.PracticePostalCode);
        Assert.Null(p.PracticePostalCode5);
        Assert.Equal("4165550199", p.PracticePhone);
    }

    [Fact]
    public void Map_ZipPlusFourWithDash_Uses5Digits()
    {
        Assert.Equal("30342", Sample.Row("1000000008").PracticePostalCode5);
    }

    [Fact]
    public void Map_ShortPostalCode_HasNoPostalCode5()
    {
        Assert.Null(Sample.Row("1000000019").PracticePostalCode5);
    }

    [Fact]
    public void Map_MultiPartCredential_IsNormalized()
    {
        var p = Sample.Row("1000000009");

        Assert.Equal("PHDRN", p.CredentialNormalized);
        Assert.Equal(ProviderSexConstants.NotSpecified, p.Sex);
    }

    [Theory]
    [InlineData("U", ProviderSexConstants.Unknown)]
    [InlineData("u", ProviderSexConstants.Unknown)]
    [InlineData("X", ProviderSexConstants.NotSpecified)]
    public void Map_SexCode_UIsUnknownAndNotRejected(string code, ProviderSexConstants expected)
    {
        var header = Sample.Header();
        var record = NppesFileReader.Read(Sample.Path).First(x => x.Fields[header[NppesColumns.Npi]] == "1000000009");
        var fields = record.Fields.ToArray();
        fields[header[NppesColumns.Sex]] = code;

        Assert.Equal(expected, new NppesRowMapper(header).Map(fields).Sex);
    }

    [Fact]
    public void Map_TooLongValue_IsCutAndCounted()
    {
        var mapper = new NppesRowMapper(Sample.Header());
        var record = NppesFileReader.Read(Sample.Path).First(x => x.Fields[0] == "1000000010");

        var p = mapper.Map(record.Fields);

        Assert.Equal(Provider.MaxLengthValues.LastName, p.LastName!.Length);
        Assert.Equal(1, mapper.Truncations[NppesColumns.LastName]);
        Assert.Equal("Suite, \"Quoted\" Plaza, Building 9", p.PracticeAddressLine1);
    }

    [Fact]
    public void Map_OtherName_HasType()
    {
        var p = Sample.Row("1000000011");

        Assert.Equal("Janet", p.OtherFirstName);
        Assert.Equal(ProviderOtherNameTypeConstants.FormerName, p.OtherNameType);
    }

    [Fact]
    public void Map_Unicode_IsPreserved()
    {
        var p = Sample.Row("1000000020");

        Assert.Equal("Zoë", p.FirstName);
        Assert.Equal("São Paulo", p.PracticeCity);
    }

    [Fact]
    public void Map_RejectedRow_ExplainsWhy()
    {
        var all = Sample.MapAll();

        Assert.Contains("not a 10 digit NPI", all[11].Rejection!.Message);
        Assert.Contains("Last Update Date", all[12].Rejection!.Message);
        Assert.Equal("1000000013", all[12].Rejection!.Npi);
        Assert.Contains("Entity Type Code", all[13].Rejection!.Message);
        Assert.Contains("columns", all[17].Rejection!.Message);
    }
}
